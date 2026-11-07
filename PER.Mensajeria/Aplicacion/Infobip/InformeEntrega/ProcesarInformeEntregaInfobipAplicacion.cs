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

/// <summary>
/// Registra los informes de entrega de Infobip y actualiza el envio del nucleo solo
/// hacia delante. Un informe repetido (mismo <c>messageId</c> y estado) se ignora.
/// </summary>
public class ProcesarInformeEntregaInfobipAplicacion :
    IProcesarInformeEntregaInfobipAplicacion
{
    private const string EstadoInformeIgnorado = "ignorado";
    private const string EstadoInformeSinEnlace = "sin_enlace";
    private const string EstadoInformeSinCambio = "sin_cambio";
    private const int CodigoVentanaCerrada = 7010;

    private static readonly HashSet<string> EstadosNoEntregado = new(
        StringComparer.OrdinalIgnoreCase)
    {
        "UNDELIVERABLE",
        "REJECTED",
        "EXPIRED"
    };

    private readonly IUnitOfWork unitOfWork;
    private readonly IRegistroNotificacionAdministrador registroNotificacion;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<ProcesarInformeEntregaInfobipAplicacion> logger;

    public ProcesarInformeEntregaInfobipAplicacion(
        IUnitOfWork unitOfWork,
        IRegistroNotificacionAdministrador registroNotificacion,
        TimeProvider timeProvider,
        ILogger<ProcesarInformeEntregaInfobipAplicacion> logger)
    {
        this.unitOfWork = unitOfWork;
        this.registroNotificacion = registroNotificacion;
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

        DAOEnvioMensaje? envio = await unitOfWork.EnvioMensajeRepositorio.Get()
            .SingleOrDefaultAsync(
                envioActual => envioActual.ID == intento.IDEnvioMensaje,
                cancellationToken);
        string estadoAnterior = envio?.IDEstadoEnvioMensaje ?? string.Empty;
        bool pasoANoEntregado = false;

        if (envio is not null)
        {
            pasoANoEntregado = ActualizarEnvio(envio, informe, estado);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        DTOResultadoRecepcionInformeEntregaInfobip resultado = CrearResultado(
            dao,
            ObtenerEstadoResultado(envio, pasoANoEntregado),
            registrado: true);
        resultado.IDEnvioMensaje = intento.IDEnvioMensaje;
        resultado.EstadoEnvioMensaje = envio?.IDEstadoEnvioMensaje;

        if (pasoANoEntregado && envio is not null)
        {
            await RegistrarNotificacionNoEntregadoAsync(
                informe,
                estado,
                envio,
                intento,
                fechaRecepcion,
                cancellationToken);
        }

        if (envio is not null)
        {
            unitOfWork.EnvioMensajeRepositorio.LiberarRastreo(envio);
        }

        unitOfWork.InformeEntregaInfobipRepositorio.LiberarRastreo(dao);
        unitOfWork.IntentoEnvioMensajeInfobipRepositorio.LiberarRastreo(intento);
        logger.LogInformation(
            "Informe de entrega Infobip {MessageId} procesado. EstadoAnterior={EstadoAnterior}, EstadoActual={EstadoActual}",
            messageId,
            estadoAnterior,
            envio?.IDEstadoEnvioMensaje);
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

    private bool ActualizarEnvio(
        DAOEnvioMensaje envio,
        DTOInfobipInformeEntrega informe,
        DTOInfobipEstadoEnvio estado)
    {
        string estadoAnterior = envio.IDEstadoEnvioMensaje;
        string grupo = estado.GroupName ?? string.Empty;

        if (string.Equals(grupo, "DELIVERED", StringComparison.OrdinalIgnoreCase))
        {
            if (estadoAnterior is EstadoEnvioMensajeConstante.Pendiente
                or EstadoEnvioMensajeConstante.Enviado)
            {
                envio.IDEstadoEnvioMensaje = EstadoEnvioMensajeConstante.Entregado;
                envio.Error = null;
                unitOfWork.EnvioMensajeRepositorio.Actualizar(envio);
                return false;
            }

            return false;
        }

        if (!EstadosNoEntregado.Contains(grupo))
        {
            return false;
        }

        if (estadoAnterior is EstadoEnvioMensajeConstante.Leido
            or EstadoEnvioMensajeConstante.Entregado
            or EstadoEnvioMensajeConstante.NoEntregado)
        {
            return false;
        }

        envio.IDEstadoEnvioMensaje = EstadoEnvioMensajeConstante.NoEntregado;
        envio.Error = CrearTextoError(informe, estado);
        unitOfWork.EnvioMensajeRepositorio.Actualizar(envio);
        return true;
    }

    private async Task RegistrarNotificacionNoEntregadoAsync(
        DTOInfobipInformeEntrega informe,
        DTOInfobipEstadoEnvio estado,
        DAOEnvioMensaje envio,
        DAOIntentoEnvioMensajeInfobip intento,
        DateTime fechaCreacion,
        CancellationToken cancellationToken)
    {
        DAOMensaje? mensaje = await unitOfWork.MensajeRepositorio.GetNoTracking()
            .SingleOrDefaultAsync(
                mensajeActual => mensajeActual.ID == envio.IDMensaje,
                cancellationToken);
        long? idConversacion = null;

        if (mensaje is not null)
        {
            idConversacion = await unitOfWork.LineaConversacionRepositorio.GetNoTracking()
                .Where(linea => linea.ID == mensaje.IDLineaConversacion)
                .Select(linea => (long?)linea.IDConversacion)
                .SingleOrDefaultAsync(cancellationToken);
        }

        string destinatario = ObtenerDestinatario(informe)
            ?? mensaje?.TelefonoDestino
            ?? intento.MessageIDInfobip
            ?? string.Empty;
        List<DatoNotificacionAdministrador> datos = [];
        AgregarDato(datos, "id_mensaje", envio.IDMensaje.ToString(CultureInfo.InvariantCulture));
        AgregarDato(datos, "id_conversacion", idConversacion?.ToString(CultureInfo.InvariantCulture));
        AgregarDato(datos, "id_envio_mensaje", envio.ID.ToString(CultureInfo.InvariantCulture));
        AgregarDato(datos, "message_id_infobip", informe.MessageId ?? intento.MessageIDInfobip);
        AgregarDato(datos, "destinatario", destinatario);
        AgregarDato(datos, "estado_infobip", estado.Name);
        AgregarDato(datos, "grupo_estado_infobip", estado.GroupName);
        AgregarDato(
            datos,
            "id_error_infobip",
            informe.Error?.Id?.ToString(CultureInfo.InvariantCulture));
        AgregarDato(datos, "error_infobip", informe.Error?.Name);
        AgregarDato(datos, "descripcion_error_infobip", informe.Error?.Description);
        AgregarDato(
            datos,
            "error_permanente",
            informe.Error?.Permanent is bool permanente
                ? (permanente ? "true" : "false")
                : null);
        AgregarDato(datos, "enviado_en", FormatearFecha(informe.SentAt));
        AgregarDato(datos, "finalizado_en", FormatearFecha(informe.DoneAt));
        AgregarDato(datos, "callback_data", informe.CallbackData);

        await registroNotificacion.RegistrarAsync(
            new SolicitudRegistroNotificacionAdministrador
            {
                Tipo = TipoNotificacionAdministradorConstante.MensajeNoEntregado,
                Resumen = CrearResumen(informe, estado, destinatario),
                IDConversacion = idConversacion,
                IDMensaje = envio.IDMensaje,
                FechaCreacion = fechaCreacion,
                Datos = datos
            },
            cancellationToken);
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

        // Infobip envia los instantes en UTC (o con su propio desfase). Se guarda
        // la hora local del proceso para que coincida con el resto de fechas.
        return TimeZoneInfo.ConvertTime(fecha, timeProvider.LocalTimeZone).DateTime;
    }

    private string FormatearFecha(string? valor)
    {
        return ObtenerFecha(valor)?.ToString("O", CultureInfo.InvariantCulture)
            ?? string.Empty;
    }

    private static string? ObtenerDestinatario(DTOInfobipInformeEntrega informe)
    {
        return !string.IsNullOrWhiteSpace(informe.To)
            ? informe.To
            : informe.Contact?.PhoneNumber;
    }

    private static string CrearTextoError(
        DTOInfobipInformeEntrega informe,
        DTOInfobipEstadoEnvio estado)
    {
        string nombre = informe.Error?.Name ?? estado.Name ?? "ERROR";
        string descripcion = informe.Error?.Description
            ?? estado.Description
            ?? string.Empty;
        string codigo = informe.Error?.Id?.ToString(CultureInfo.InvariantCulture)
            ?? estado.Id?.ToString(CultureInfo.InvariantCulture)
            ?? string.Empty;

        if (string.IsNullOrWhiteSpace(codigo))
        {
            return string.IsNullOrWhiteSpace(descripcion)
                ? nombre
                : $"{nombre}: {descripcion}";
        }

        return string.IsNullOrWhiteSpace(descripcion)
            ? $"{nombre} ({codigo})"
            : $"{nombre} ({codigo}): {descripcion}";
    }

    private static string CrearResumen(
        DTOInfobipInformeEntrega informe,
        DTOInfobipEstadoEnvio estado,
        string destinatario)
    {
        if (informe.Error?.Id == CodigoVentanaCerrada)
        {
            return $"Mensaje no entregado a {destinatario}: fuera de la ventana de 24 h "
                + $"(7010 EC_NO_SESSION)";
        }

        string nombre = informe.Error?.Name ?? estado.Name ?? "ERROR";
        string codigo = informe.Error?.Id?.ToString(CultureInfo.InvariantCulture)
            ?? estado.Id?.ToString(CultureInfo.InvariantCulture)
            ?? string.Empty;
        return $"Mensaje no entregado a {destinatario}: {nombre} ({codigo})";
    }

    private static void AgregarDato(
        List<DatoNotificacionAdministrador> datos,
        string clave,
        string? valor)
    {
        if (!string.IsNullOrWhiteSpace(valor))
        {
            datos.Add(new DatoNotificacionAdministrador(clave, valor));
        }
    }

    private static string ObtenerEstadoResultado(
        DAOEnvioMensaje? envio,
        bool pasoANoEntregado)
    {
        if (pasoANoEntregado || envio?.IDEstadoEnvioMensaje == EstadoEnvioMensajeConstante.NoEntregado)
        {
            return EstadoEnvioMensajeConstante.NoEntregado;
        }

        if (envio?.IDEstadoEnvioMensaje == EstadoEnvioMensajeConstante.Entregado)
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
