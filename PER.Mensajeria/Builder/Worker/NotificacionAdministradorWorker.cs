using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.Repositorio.NotificacionAdministrador;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Builder.Worker;

/// <summary>
/// Entrega al administrador las notificaciones pendientes. La entrega es al menos
/// una vez: si la pasarela falla, la notificacion se reintenta hasta
/// <see cref="ConfiguracionNotificacionAdministrador.MaximoIntentos"/>.
/// </summary>
public class NotificacionAdministradorWorker : BackgroundService
{
    /// <summary>Longitud maxima con la que se guarda el mensaje del ultimo error.</summary>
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

    /// <summary>
    /// Recupera las notificaciones que una parada anterior dejo en proceso y
    /// despues sondea y entrega las pendientes.
    /// </summary>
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

    /// <summary>
    /// Devuelve a pendiente todas las notificaciones que quedaron en proceso. Se
    /// usa al arrancar el worker.
    /// </summary>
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

    /// <summary>Procesa, como maximo, un lote de notificaciones pendientes.</summary>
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
        await using AsyncServiceScope alcance = serviceScopeFactory.CreateAsyncScope();
        IUnitOfWork unitOfWork = alcance.ServiceProvider.GetRequiredService<IUnitOfWork>();
        INotificacionAdministradorRepositorio repositorio = unitOfWork
            .NotificacionAdministradorRepositorio;
        IPasarelaNotificacionAdministrador pasarela = alcance.ServiceProvider
            .GetRequiredService<IPasarelaNotificacionAdministrador>();

        List<DAONotificacionAdministrador> pendientes = await repositorio
            .ObtenerPendientesAsync(configuracion.TamanoLote, cancellationToken);
        int procesadas = 0;
        bool huboFallo = false;

        foreach (DAONotificacionAdministrador notificacion in pendientes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                repositorio.MarcarEnProceso(notificacion);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                huboFallo = true;
                logger.LogError(
                    excepcion,
                    "No se pudo marcar en proceso una notificacion al administrador. ID={ID}, Tipo={Tipo}",
                    notificacion.ID,
                    notificacion.IDTipoNotificacionAdministrador);
                continue;
            }

            try
            {
                await pasarela.EnviarAsync(Convertir(notificacion), cancellationToken);
                repositorio.MarcarEnviada(notificacion, ObtenerFechaActual());
                await unitOfWork.SaveChangesAsync(cancellationToken);
                procesadas++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                huboFallo = true;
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
                }
            }
        }

        return new ResultadoCiclo(procesadas, huboFallo);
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
}
