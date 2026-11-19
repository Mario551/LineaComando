using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>Al retirar la reacción el contenido queda nulo.</summary>
public class ConversionReaccionInfobip : IEstrategiaConversionMensajeInfobip
{
    private const string AccionRetirada = "REMOVED";

    public IReadOnlyCollection<string> TiposInfobip { get; } = ["REACTION"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        ReactionMessageInfobip? reaccion = mensaje.ReactionMessageInfobip;
        if (reaccion is null)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion REACTION no contiene su detalle persistido.");
        }

        bool retirada = string.Equals(
            reaccion.Action,
            AccionRetirada,
            StringComparison.OrdinalIgnoreCase);
        string? contenido = retirada || string.IsNullOrWhiteSpace(reaccion.Emoji)
            ? null
            : reaccion.Emoji;

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensajeConstante.Reaccion,
                contenido,
                []));
    }
}
