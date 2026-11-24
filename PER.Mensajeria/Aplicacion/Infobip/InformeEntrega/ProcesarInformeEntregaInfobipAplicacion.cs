using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.Infobip.DAO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.Aplicacion.Infobip.InformeEntrega;

/// <summary>Solo actualiza el envío hacia delante; un informe repetido (messageId y estado) se ignora.</summary>
public class ProcesarInformeEntregaInfobipAplicacion :
    IProcesarInformeEntregaInfobipAplicacion
{
    private const string EstadoInformeIgnorado = "ignorado";
    private const string EstadoInformeSinEnlace = "sin_enlace";
    private const string EstadoInformeSinCambio = "sin_cambio";

    private readonly IUnitOfWork unitOfWork;
    private readonly AplicacionInformeEntregaInfobip aplicacionInforme;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<ProcesarInformeEntregaInfobipAplicacion> logger;

    public ProcesarInformeEntregaInfobipAplicacion(
        IUnitOfWork unitOfWork,
        IRegistroNotificacionAdministrador registroNotificacion,
        TimeProvider timeProvider,
        ILogger<ProcesarInformeEntregaInfobipAplicacion> logger)
    {
        this.unitOfWork = unitOfWork;
        aplicacionInforme = new AplicacionInformeEntregaInfobip(unitOfWork, registroNotificacion);
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    public async Task<IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip>> EjecutarAsync(
        IReadOnlyList<DTOInfobipInformeEntrega> informes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(informes);

        if (informes.Count == 0)
        {
            return [];
        }

        bool transaccionIniciada = false;

        try
        {
            await unitOfWork.BeginTransactionAsync(cancellationToken);
            transaccionIniciada = true;
            List<DTOResultadoRecepcionInformeEntregaInfobip> resultados = [];

            foreach (DTOInfobipInformeEntrega informe in informes)
            {
                resultados.Add(await ProcesarAsync(informe, cancellationToken));
            }

            await unitOfWork.CommitTransactionAsync(cancellationToken);
            transaccionIniciada = false;
            return resultados;
        }
        catch
        {
            if (transaccionIniciada)
            {
                await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            }

            throw;
        }
    }

    private async Task<DTOResultadoRecepcionInformeEntregaInfobip> ProcesarAsync(
        DTOInfobipInformeEntrega informe,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(informe);
        string messageId = informe.MessageId?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(messageId))
        {
            throw new InvalidOperationException(
                "El informe de entrega Infobip no contiene 'messageId'.");
        }

        DTOInfobipEstadoEnvio estado = informe.Status
            ?? throw new InvalidOperationException(
                $"El informe de entrega Infobip '{messageId}' no contiene 'status'.");
        int idEstado = estado.Id
            ?? throw new InvalidOperationException(
                $"El informe de entrega Infobip '{messageId}' no contiene 'status.id'.");

        DAOInformeEntregaInfobip? existente = await unitOfWork
            .InformeEntregaInfobipRepositorio
            .GetNoTracking()
            .SingleOrDefaultAsync(
                informeActual => informeActual.MessageIDInfobip == messageId
                    && informeActual.IDEstadoInfobip == idEstado,
                cancellationToken);

        if (existente is not null)
        {
            return CrearResultado(existente, EstadoInformeIgnorado, ignorado: true);
        }

        DateTime fechaRecepcion = DateTime.Now;
        DAOInformeEntregaInfobip dao = Mapear(informe, estado, fechaRecepcion);
        DAOIntentoEnvioMensajeInfobip? intento = await ObtenerIntentoAsync(
            messageId,
            cancellationToken);

        if (intento is null)
        {
            await unitOfWork.InformeEntregaInfobipRepositorio.AgregarAsync(
                dao,
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            unitOfWork.InformeEntregaInfobipRepositorio.LiberarRastreo(dao);
            logger.LogInformation(
                "Informe de entrega Infobip {MessageId} sin intento de envio asociado; se guarda sin enlace.",
                messageId);

            return CrearResultado(dao, EstadoInformeSinEnlace, registrado: true);
        }

        dao.IDIntentoEnvioMensajeInfobip = intento.ID;
        await unitOfWork.InformeEntregaInfobipRepositorio.AgregarAsync(
            dao,
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        ResultadoAplicacionInformeEntregaInfobip aplicacion = await aplicacionInforme.AplicarAsync(
            dao,
            intento,
            cancellationToken);

        DTOResultadoRecepcionInformeEntregaInfobip resultado = CrearResultado(
            dao,
            ObtenerEstadoResultado(aplicacion),
            registrado: true);
        resultado.IDEnvioMensaje = intento.IDEnvioMensaje;
        resultado.EstadoEnvioMensaje = aplicacion.EstadoEnvio;

        unitOfWork.InformeEntregaInfobipRepositorio.LiberarRastreo(dao);
        unitOfWork.IntentoEnvioMensajeInfobipRepositorio.LiberarRastreo(intento);
        logger.LogInformation(
            "Informe de entrega Infobip {MessageId} procesado. EstadoActual={EstadoActual}",
            messageId,
            aplicacion.EstadoEnvio);
        return resultado;
    }

    private async Task<DAOIntentoEnvioMensajeInfobip?> ObtenerIntentoAsync(
        string messageId,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.IntentoEnvioMensajeInfobipRepositorio.Get()
            .Where(intento => intento.MessageIDInfobip == messageId)
            .OrderByDescending(intento => intento.FechaInicio)
            .ThenByDescending(intento => intento.ID)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private DAOInformeEntregaInfobip Mapear(
        DTOInfobipInformeEntrega informe,
        DTOInfobipEstadoEnvio estado,
        DateTime fechaRecepcion)
    {
        return new DAOInformeEntregaInfobip
        {
            MessageIDInfobip = informe.MessageId!.Trim(),
            IDEstadoInfobip = estado.Id!.Value,
            EstadoInfobip = estado.Name ?? string.Empty,
            IDGrupoEstadoInfobip = estado.GroupId ?? 0,
            GrupoEstadoInfobip = estado.GroupName ?? string.Empty,
            DescripcionEstadoInfobip = estado.Description,
            IDErrorInfobip = informe.Error?.Id,
            ErrorInfobip = informe.Error?.Name,
            DescripcionErrorInfobip = informe.Error?.Description,
            GrupoErrorInfobip = informe.Error?.GroupName,
            ErrorPermanente = informe.Error?.Permanent,
            EnviadoEn = ObtenerFecha(informe.SentAt),
            FinalizadoEn = ObtenerFecha(informe.DoneAt),
            CallbackData = informe.CallbackData,
            Destinatario = ObtenerDestinatario(informe),
            Canal = informe.Channel,
            FechaRecepcion = fechaRecepcion
        };
    }

    private DateTime? ObtenerFecha(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        if (!DateTimeOffset.TryParse(
                valor,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out DateTimeOffset fecha))
        {
            throw new InvalidOperationException(
                $"El informe de entrega Infobip contiene una fecha invalida: '{valor}'.");
        }

        // Infobip envía UTC o su propio desfase; se guarda la hora local como el resto de fechas.
        return TimeZoneInfo.ConvertTime(fecha, timeProvider.LocalTimeZone).DateTime;
    }

    private static string? ObtenerDestinatario(DTOInfobipInformeEntrega informe)
    {
        return !string.IsNullOrWhiteSpace(informe.To)
            ? informe.To
            : informe.Contact?.PhoneNumber;
    }

    private static string ObtenerEstadoResultado(ResultadoAplicacionInformeEntregaInfobip aplicacion)
    {
        if (aplicacion.PasoANoEntregado
            || aplicacion.EstadoEnvio == EstadoEnvioMensajeConstante.NoEntregado)
        {
            return EstadoEnvioMensajeConstante.NoEntregado;
        }

        if (aplicacion.EstadoEnvio == EstadoEnvioMensajeConstante.Entregado)
        {
            return EstadoEnvioMensajeConstante.Entregado;
        }

        return EstadoInformeSinCambio;
    }

    private static DTOResultadoRecepcionInformeEntregaInfobip CrearResultado(
        DAOInformeEntregaInfobip informe,
        string estado,
        bool registrado = false,
        bool ignorado = false)
    {
        return new DTOResultadoRecepcionInformeEntregaInfobip
        {
            MessageId = informe.MessageIDInfobip,
            IDInformeEntregaInfobip = informe.ID,
            Estado = estado,
            Registrado = registrado,
            Ignorado = ignorado
        };
    }
}
