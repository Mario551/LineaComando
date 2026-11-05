using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Convierte un sticker de Infobip en un archivo WebP, igual que la conversion de
/// medios con sus imagenes.
/// </summary>
public class ConversionStickerInfobip : IEstrategiaConversionMensajeInfobip
{
    public const string TipoContenido = "image/webp";

    public IReadOnlyCollection<string> TiposInfobip { get; } = ["STICKER"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        StickerMessageInfobip? sticker = mensaje.StickerMessageInfobip;
        string? url = sticker?.Url;

        if (string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion STICKER no contiene una URL absoluta valida.");
        }

        DTOArchivoMensaje archivo = new()
        {
            NombreArchivo = Path.GetFileName(uri.AbsolutePath),
            TipoContenido = TipoContenido,
            UbicacionArchivo = url,
            ProveedorAlmacenamiento = "infobip",
            IdentificadorExternoArchivo = recepcion.MessageId
        };

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensajeConstante.Sticker,
                null,
                [archivo]));
    }
}
