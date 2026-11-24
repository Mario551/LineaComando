namespace PER.Mensajeria.Aplicacion.EnvioVentana;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.VentanaConversacion;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DTO;

/// <summary>Solo convierte el primer mensaje: la plantilla reabre la conversación.</summary>
public interface IPlantillaFueraDeVentanaAplicacion
{
    bool EstaConfigurada { get; }

    /// <summary>No prepara otra si ya se envió una en esta conversación cerrada.</summary>
    Task<ResultadoPreparacionPlantillaFueraDeVentana> PrepararAsync(
        DTOEnvioMensajePendiente mensaje,
        EstadoVentanaConversacion ventana,
        CancellationToken cancellationToken);

    /// <summary>Después de que el canal confirme el envío.</summary>
    void MarcarEnviada(long idConversacion);
}

public sealed class ResultadoPreparacionPlantillaFueraDeVentana
{
    public bool PuedeEnviar { get; init; }

    public DTOEnvioMensajePendiente? Mensaje { get; init; }

    /// <summary>Para trazas.</summary>
    public string? Motivo { get; init; }
}

public sealed class PlantillaFueraDeVentanaAplicacion
    : IPlantillaFueraDeVentanaAplicacion
{
    private const string EstadoIntentoFallido = "fallido";

    private readonly IUnitOfWork unitOfWork;
    private readonly ConfiguracionPlantillaFueraDeVentana configuracion;
    private readonly IRegistroPlantillaFueraDeVentanaServicio registro;
    private readonly ILogger<PlantillaFueraDeVentanaAplicacion>? logger;

    public PlantillaFueraDeVentanaAplicacion(
        IUnitOfWork unitOfWork,
        ConfiguracionPlantillaFueraDeVentana configuracion,
        IRegistroPlantillaFueraDeVentanaServicio registro,
        ILogger<PlantillaFueraDeVentanaAplicacion>? logger = null)
    {
        this.unitOfWork = unitOfWork;
        this.configuracion = configuracion;
        this.registro = registro;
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
        DateTime? fechaUltimoEntrante,
        CancellationToken cancellationToken)
    {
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
                    && intento.IDEstado != EstadoIntentoFallido
                    && (fechaUltimoEntrante == null
                        || intento.FechaInicio > fechaUltimoEntrante.Value)
                select intento.ID)
                .AnyAsync(cancellationToken);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            // Sin el componente Infobip no hay tabla de intentos; el registro en memoria sigue limitando a una plantilla.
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
