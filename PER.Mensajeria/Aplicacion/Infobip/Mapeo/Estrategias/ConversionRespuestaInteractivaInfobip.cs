using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Convierte las respuestas de boton y de lista de Infobip, ademas de las
/// respuestas rapidas de plantilla (<c>BUTTON</c>).
/// </summary>
public class ConversionRespuestaInteractivaInfobip : IEstrategiaConversionMensajeInfobip
{
    public IReadOnlyCollection<string> TiposInfobip { get; } =
        ["INTERACTIVE_BUTTON_REPLY", "INTERACTIVE_LIST_REPLY", "BUTTON"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;

        DTORespuestaInteractivaMensaje? respuesta = mensaje.Type switch
        {
            "INTERACTIVE_BUTTON_REPLY" => ConvertirBoton(
                mensaje.InteractiveButtonReplyMessageInfobip),
            "INTERACTIVE_LIST_REPLY" => ConvertirLista(
                mensaje.InteractiveListReplyMessageInfobip),
            "BUTTON" => ConvertirBotonPlantilla(mensaje.ButtonMessageInfobip),
            _ => null
        };

        if (respuesta is null)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                $"La recepcion {mensaje.Type} no contiene su detalle persistido.");
        }

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensajeConstante.RespuestaInteractiva,
                respuesta.TituloOpcion,
                [],
                respuestaInteractiva: respuesta));
    }

    private static DTORespuestaInteractivaMensaje? ConvertirBoton(
        InteractiveButtonReplyMessageInfobip? origen)
    {
        if (origen is null || string.IsNullOrWhiteSpace(origen.Id))
        {
            return null;
        }

        return new DTORespuestaInteractivaMensaje
        {
            IdentificadorOpcion = origen.Id,
            TituloOpcion = origen.Title
        };
    }

    private static DTORespuestaInteractivaMensaje? ConvertirLista(
        InteractiveListReplyMessageInfobip? origen)
    {
        if (origen is null || string.IsNullOrWhiteSpace(origen.Id))
        {
            return null;
        }

        return new DTORespuestaInteractivaMensaje
        {
            IdentificadorOpcion = origen.Id,
            TituloOpcion = origen.Title,
            DescripcionOpcion = origen.Description
        };
    }

    private static DTORespuestaInteractivaMensaje? ConvertirBotonPlantilla(
        ButtonMessageInfobip? origen)
    {
        if (origen is null || string.IsNullOrWhiteSpace(origen.Payload))
        {
            return null;
        }

        return new DTORespuestaInteractivaMensaje
        {
            IdentificadorOpcion = origen.Payload,
            TituloOpcion = origen.Text
        };
    }
}
