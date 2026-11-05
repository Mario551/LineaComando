namespace PER.Mensajeria.Aplicacion.EnvioVentana;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.VentanaConversacion;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DTO;

/// <summary>
/// Prepara el envio de una plantilla aprobada cuando la ventana de 24 h esta
/// cerrada. Solo convierte el primer mensaje de la conversacion cerrada: la
/// plantilla sirve para reabrir la conversacion y, cuando el cliente responda,
/// la ventana se abre y la IA podra enviar el resto de mensajes.
/// </summary>
public interface IPlantillaFueraDeVentanaAplicacion
{
    /// <summary>Indica si el host configuro una plantilla fuera de la ventana.</summary>
    bool EstaConfigurada { get; }

    /// <summary>
    /// Decide si el mensaje se puede enviar como plantilla. Si ya se envio una
    /// plantilla en esta conversacion cerrada, no se prepara otra.
    /// </summary>
    Task<ResultadoPreparacionPlantillaFueraDeVentana> PrepararAsync(
        DTOEnvioMensajePendiente mensaje,
        EstadoVentanaConversacion ventana,
        CancellationToken cancellationToken);

    /// <summary>
    /// Marca la conversacion como atendida con una plantilla despues de que el
    /// canal confirmo el envio.
    /// </summary>
    void MarcarEnviada(long idConversacion);
}

/// <summary>Resultado de preparar un envio con plantilla fuera de la ventana.</summary>
public sealed class ResultadoPreparacionPlantillaFueraDeVentana
{
    /// <summary>Indica si se debe enviar la plantilla en lugar del mensaje original.</summary>
    public bool PuedeEnviar { get; init; }

    /// <summary>Mensaje adaptado con los datos de la plantilla, si procede.</summary>
    public DTOEnvioMensajePendiente? Mensaje { get; init; }

    /// <summary>Motivo por el que no se preparo la plantilla, para trazas.</summary>
    public string? Motivo { get; init; }
}

/// <summary>
/// Implementacion por defecto de <see cref="IPlantillaFueraDeVentanaAplicacion"/>.
/// </summary>
public sealed class PlantillaFueraDeVentanaAplicacion
    : IPlantillaFueraDeVentanaAplicacion
{
    private readonly IUnitOfWork unitOfWork;
    private readonly ConfiguracionPlantillaFueraDeVentana configuracion;
    private readonly IRegistroPlantillaFueraDeVentanaServicio registro;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<PlantillaFueraDeVentanaAplicacion>? logger;

    public PlantillaFueraDeVentanaAplicacion(
        IUnitOfWork unitOfWork,
        ConfiguracionPlantillaFueraDeVentana configuracion,
        IRegistroPlantillaFueraDeVentanaServicio registro,
        TimeProvider timeProvider,
        ILogger<PlantillaFueraDeVentanaAplicacion>? logger = null)
    {
        this.unitOfWork = unitOfWork;
        this.configuracion = configuracion;
        this.registro = registro;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    public bool EstaConfigurada => configuracion.Configurada;

    public async Task<ResultadoPreparacionPlantillaFueraDeVentana> PrepararAsync(
        DTOEnvioMensajePendiente mensaje,
        EstadoVentanaConversacion ventana,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        ArgumentNullException.ThrowIfNull(ventana);

        if (!configuracion.Configurada)
        {
            return new ResultadoPreparacionPlantillaFueraDeVentana
            {
                Motivo = "No hay una plantilla fuera de la ventana configurada."
            };
        }

        long idConversacion = mensaje.Mensaje.IDConversacion;
        DateTime? fechaUltimoEntrante = ventana.FechaUltimoMensajeEntrante;

        if (registro.YaEnviada(idConversacion, fechaUltimoEntrante)
            || await ExisteIntentoPlantillaAsync(
                idConversacion,
                fechaUltimoEntrante,
                cancellationToken))
        {
            return new ResultadoPreparacionPlantillaFueraDeVentana
            {
                Motivo = "La conversación cerrada ya se atendió con una plantilla."
            };
        }

        ContextoPlantillaFueraDeVentana contexto = new(
            mensaje.NombreParticipante,
            mensaje.IdentificadorDestinatario,
            mensaje.Mensaje.TipoMensaje,
            RecortarTexto(mensaje.Mensaje.Contenido));

        IReadOnlyList<string> marcadores = configuracion.ObtenerMarcadores(contexto);

        return new ResultadoPreparacionPlantillaFueraDeVentana
        {
            PuedeEnviar = true,
            Mensaje = CrearMensajePlantilla(mensaje, marcadores)
        };
    }

    public void MarcarEnviada(long idConversacion)
    {
        registro.MarcarEnviada(idConversacion);
    }

    private async Task<bool> ExisteIntentoPlantillaAsync(
        long idConversacion,
        DateTime? fechaUltimoEntranteUtc,
        CancellationToken cancellationToken)
    {
        // fecha_mensaje se guarda en UTC, pero FechaInicio del intento se guarda
        // con DateTime.Now (hora local). Para comparar ambas fechas se convierte
        // el ultimo entrante de UTC a la hora local del TimeProvider.
        DateTime? fechaUltimoEntranteLocal = fechaUltimoEntranteUtc is null
            ? null
            : DateTime.SpecifyKind(
                TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.SpecifyKind(
                        fechaUltimoEntranteUtc.Value,
                        DateTimeKind.Utc),
                    timeProvider.LocalTimeZone),
                DateTimeKind.Unspecified);

        try
        {
            return await (
                from intento in unitOfWork.IntentoEnvioMensajeInfobipRepositorio.GetNoTracking()
                join envio in unitOfWork.EnvioMensajeRepositorio.GetNoTracking()
                    on intento.IDEnvioMensaje equals envio.ID
                join mensaje in unitOfWork.MensajeRepositorio.GetNoTracking()
                    on envio.IDMensaje equals mensaje.ID
                join linea in unitOfWork.LineaConversacionRepositorio.GetNoTracking()
                    on mensaje.IDLineaConversacion equals linea.ID
                where linea.IDConversacion == idConversacion
                    && intento.Endpoint == EstrategiaAdaptacionPlantillaInfobip.Endpoint
                    && (fechaUltimoEntranteLocal == null
                        || intento.FechaInicio > fechaUltimoEntranteLocal.Value)
                select intento.ID)
                .AnyAsync(cancellationToken);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            // Un host puede usar la ventana sin el componente Infobip. En ese caso
            // la tabla de intentos no existe y no hay nada que consultar; el
            // registro en memoria sigue impidiendo mas de una plantilla.
            logger?.LogWarning(
                excepcion,
                "No fue posible consultar los intentos de plantilla de la conversacion {IDConversacion}.",
                idConversacion);
            return false;
        }
    }

    private DTOEnvioMensajePendiente CrearMensajePlantilla(
        DTOEnvioMensajePendiente mensaje,
        IReadOnlyList<string> marcadores)
    {
        return new DTOEnvioMensajePendiente
        {
            IDEnvioMensaje = mensaje.IDEnvioMensaje,
            Canal = mensaje.Canal,
            Cuenta = mensaje.Cuenta,
            TipoDestinatario = mensaje.TipoDestinatario,
            IdentificadorDestinatario = mensaje.IdentificadorDestinatario,
            NombreParticipante = mensaje.NombreParticipante,
            Plantilla = new DTOPlantillaMensajeSaliente
            {
                NombrePlantilla = configuracion.NombrePlantilla.Trim(),
                Idioma = configuracion.Idioma.Trim(),
                Marcadores = marcadores
            },
            Mensaje = new DTOMensajeSaliente
            {
                IDConversacion = mensaje.Mensaje.IDConversacion,
                IDLineaConversacion = mensaje.Mensaje.IDLineaConversacion,
                TipoMensaje = EstrategiaAdaptacionPlantillaInfobip.TipoMensaje,
                TelefonoOrigen = mensaje.Mensaje.TelefonoOrigen,
                TelefonoDestino = mensaje.Mensaje.TelefonoDestino,
                Contenido = mensaje.Mensaje.Contenido,
                FechaMensaje = mensaje.Mensaje.FechaMensaje
            }
        };
    }

    private static string RecortarTexto(string? contenido)
    {
        string texto = (contenido ?? string.Empty).Trim();

        return texto.Length <= ConfiguracionPlantillaFueraDeVentana.LongitudMaximaTexto
            ? texto
            : texto[..ConfiguracionPlantillaFueraDeVentana.LongitudMaximaTexto];
    }
}
