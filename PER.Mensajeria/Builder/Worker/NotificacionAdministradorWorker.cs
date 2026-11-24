using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.Repositorio.NotificacionAdministrador;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Builder.Worker;

/// <summary>Entrega al menos una vez: reintenta hasta MaximoIntentos.</summary>
public class NotificacionAdministradorWorker : BackgroundService
{
    public const int LongitudMaximaError = 2000;

    private readonly IServiceScopeFactory serviceScopeFactory;
    private readonly ConfiguracionNotificacionAdministrador configuracion;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<NotificacionAdministradorWorker> logger;

    public NotificacionAdministradorWorker(
        IServiceScopeFactory serviceScopeFactory,
        ConfiguracionNotificacionAdministrador configuracion,
        TimeProvider timeProvider,
        ILogger<NotificacionAdministradorWorker> logger)
    {
        this.serviceScopeFactory = serviceScopeFactory;
        this.configuracion = configuracion;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    public async Task EjecutarAsync(CancellationToken cancellationToken)
    {
        await RecuperarEnProcesoConReintentoAsync(cancellationToken);

        while (!cancellationToken.IsCancellationRequested)
        {
            ResultadoCiclo resultado;

            try
            {
                resultado = await ProcesarCicloAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                logger.LogError(
                    excepcion,
                    "Error en el ciclo de notificaciones al administrador. Se reintentara en {SegundosReintento} segundos.",
                    configuracion.EsperaReintento.TotalSeconds);
                await Task.Delay(
                    configuracion.EsperaReintento,
                    timeProvider,
                    cancellationToken);
                continue;
            }

            TimeSpan espera = resultado.HuboFallo
                ? configuracion.EsperaReintento
                : configuracion.IntervaloSondeo;
            await Task.Delay(espera, timeProvider, cancellationToken);
        }
    }

    public async Task<int> RecuperarEnProcesoAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope alcance = serviceScopeFactory.CreateAsyncScope();
        IUnitOfWork unitOfWork = alcance.ServiceProvider.GetRequiredService<IUnitOfWork>();
        INotificacionAdministradorRepositorio repositorio = unitOfWork
            .NotificacionAdministradorRepositorio;

        int recuperadas = await repositorio.RecuperarEnProcesoAsync(cancellationToken);
        if (recuperadas > 0)
        {
            logger.LogInformation(
                "Notificaciones al administrador recuperadas tras una parada. Cantidad={Cantidad}",
                recuperadas);
        }

        return recuperadas;
    }

    public async Task<int> EjecutarCicloAsync(CancellationToken cancellationToken)
    {
        ResultadoCiclo resultado = await ProcesarCicloAsync(cancellationToken);
        return resultado.Procesadas;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // No bloquear el arranque del host con trabajo sincrono.
        await Task.Yield();

        try
        {
            await EjecutarAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RecuperarEnProcesoConReintentoAsync(
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await RecuperarEnProcesoAsync(cancellationToken);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                logger.LogError(
                    excepcion,
                    "Error recuperando notificaciones al administrador en proceso. Se reintentara en {SegundosReintento} segundos.",
                    configuracion.EsperaReintento.TotalSeconds);
                await Task.Delay(
                    configuracion.EsperaReintento,
                    timeProvider,
                    cancellationToken);
            }
        }
    }

    private async Task<ResultadoCiclo> ProcesarCicloAsync(CancellationToken cancellationToken)
    {
        List<long> ids;
        await using (AsyncServiceScope alcance = serviceScopeFactory.CreateAsyncScope())
        {
            ids = await alcance.ServiceProvider.GetRequiredService<IUnitOfWork>()
                .NotificacionAdministradorRepositorio
                .ObtenerIDsPendientesAsync(configuracion.TamanoLote, cancellationToken);
        }

        int procesadas = 0;
        bool huboFallo = false;

        foreach (long id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ResultadoNotificacion resultado = await ProcesarNotificacionAsync(id, cancellationToken);
            procesadas += resultado == ResultadoNotificacion.Enviada ? 1 : 0;
            huboFallo |= resultado == ResultadoNotificacion.Fallo;
        }

        return new ResultadoCiclo(procesadas, huboFallo);
    }

    // Un contexto por notificación: un guardado fallido no se cuela en el de la siguiente.
    private async Task<ResultadoNotificacion> ProcesarNotificacionAsync(
        long id,
        CancellationToken cancellationToken)
    {
        await using AsyncServiceScope alcance = serviceScopeFactory.CreateAsyncScope();
        IUnitOfWork unitOfWork = alcance.ServiceProvider.GetRequiredService<IUnitOfWork>();
        INotificacionAdministradorRepositorio repositorio = unitOfWork
            .NotificacionAdministradorRepositorio;
        IPasarelaNotificacionAdministrador pasarela = alcance.ServiceProvider
            .GetRequiredService<IPasarelaNotificacionAdministrador>();
        DAONotificacionAdministrador notificacion;

        try
        {
            if (!await repositorio.ReservarAsync(id, cancellationToken))
            {
                return ResultadoNotificacion.Omitida;
            }

            notificacion = await repositorio.Get()
                .Include(actual => actual.Datos)
                .SingleAsync(actual => actual.ID == id, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            logger.LogError(
                excepcion,
                "No se pudo marcar en proceso una notificacion al administrador. ID={ID}",
                id);
            await LiberarReservaAsync(id);
            return ResultadoNotificacion.Fallo;
        }

        try
        {
            await pasarela.EnviarAsync(Convertir(notificacion), cancellationToken);
            repositorio.MarcarEnviada(notificacion, ObtenerFechaActual());
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return ResultadoNotificacion.Enviada;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            string error = Truncar(DescribirError(excepcion));
            repositorio.RegistrarIntentoFallido(notificacion, error);

            if (notificacion.Intentos >= configuracion.MaximoIntentos)
            {
                repositorio.MarcarFallida(notificacion, error);
                logger.LogError(
                    excepcion,
                    "Notificacion al administrador fallida. ID={ID}, Tipo={Tipo}, Intentos={Intentos}, UltimoError={UltimoError}",
                    notificacion.ID,
                    notificacion.IDTipoNotificacionAdministrador,
                    notificacion.Intentos,
                    error);
            }
            else
            {
                repositorio.MarcarPendiente(notificacion);
                logger.LogWarning(
                    excepcion,
                    "No se pudo entregar la notificacion al administrador. Se reintentara. ID={ID}, Tipo={Tipo}, Intentos={Intentos}, UltimoError={UltimoError}",
                    notificacion.ID,
                    notificacion.IDTipoNotificacionAdministrador,
                    notificacion.Intentos,
                    error);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcionGuardado)
            {
                logger.LogError(
                    excepcionGuardado,
                    "No se pudo guardar el resultado fallido de una notificacion al administrador. ID={ID}",
                    notificacion.ID);
                await LiberarReservaAsync(id);
            }

            return ResultadoNotificacion.Fallo;
        }
    }

    private async Task LiberarReservaAsync(long id)
    {
        try
        {
            await using AsyncServiceScope alcance = serviceScopeFactory.CreateAsyncScope();
            await alcance.ServiceProvider.GetRequiredService<IUnitOfWork>()
                .NotificacionAdministradorRepositorio
                .LiberarReservaAsync(id, CancellationToken.None);
        }
        catch (Exception excepcion)
        {
            logger.LogError(
                excepcion,
                "No se pudo devolver a pendiente la notificacion al administrador {ID}; se recuperara al reiniciar.",
                id);
        }
    }

    private DateTime ObtenerFechaActual()
    {
        return timeProvider.GetLocalNow().DateTime;
    }

    private static NotificacionAdministrador Convertir(
        DAONotificacionAdministrador notificacion)
    {
        return new NotificacionAdministrador
        {
            ID = notificacion.ID,
            Tipo = notificacion.IDTipoNotificacionAdministrador,
            Resumen = notificacion.Resumen,
            FechaCreacion = notificacion.FechaCreacion,
            IDConversacion = notificacion.IDConversacion,
            IDMensaje = notificacion.IDMensaje,
            Datos = notificacion.Datos
                .OrderBy(dato => dato.Orden)
                .Select(dato => new DatoNotificacionAdministrador(dato.Clave, dato.Valor))
                .ToList()
        };
    }

    private static string DescribirError(Exception excepcion)
    {
        if (!string.IsNullOrWhiteSpace(excepcion.Message))
        {
            return excepcion.Message;
        }

        return excepcion.GetType().Name;
    }

    private static string Truncar(string error)
    {
        if (error.Length <= LongitudMaximaError)
        {
            return error;
        }

        return error[..LongitudMaximaError];
    }

    private readonly record struct ResultadoCiclo(int Procesadas, bool HuboFallo);

    private enum ResultadoNotificacion
    {
        Enviada,
        Omitida,
        Fallo
    }
}
