using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

public class ConversionMedioInfobip : IEstrategiaConversionMensajeInfobip
{
    /// <summary>
    /// MIME que se usa cuando la URL del medio no trae extension o la extension no
    /// es coherente con el tipo Infobip. Las URLs reales de medios de Infobip no
    /// suelen tener extension.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> MimePorDefecto =
        new Dictionary<string, string>
        {
            ["IMAGE"] = "image/jpeg",
            ["VIDEO"] = "video/mp4",
            ["VOICE"] = "audio/ogg",
            ["AUDIO"] = "application/octet-stream",
            ["DOCUMENT"] = "application/octet-stream"
        };

    public static readonly IReadOnlyDictionary<(string Tipo, string Extension), string> TiposContenido =
        new Dictionary<(string Tipo, string Extension), string>
        {
            [("IMAGE", ".jpg")] = "image/jpeg",
            [("IMAGE", ".jpeg")] = "image/jpeg",
            [("IMAGE", ".png")] = "image/png",
            [("IMAGE", ".gif")] = "image/gif",
            [("IMAGE", ".webp")] = "image/webp",
            [("DOCUMENT", ".pdf")] = "application/pdf",
            [("DOCUMENT", ".txt")] = "text/plain",
            [("DOCUMENT", ".csv")] = "text/csv",
            [("DOCUMENT", ".doc")] = "application/msword",
            [("DOCUMENT", ".docx")] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [("DOCUMENT", ".xls")] = "application/vnd.ms-excel",
            [("DOCUMENT", ".xlsx")] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            [("DOCUMENT", ".ppt")] = "application/vnd.ms-powerpoint",
            [("DOCUMENT", ".pptx")] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            [("AUDIO", ".ogg")] = "audio/ogg",
            [("AUDIO", ".mp3")] = "audio/mpeg",
            [("AUDIO", ".aac")] = "audio/aac",
            [("AUDIO", ".amr")] = "audio/amr",
            [("AUDIO", ".opus")] = "audio/opus",
            [("AUDIO", ".wav")] = "audio/wav",
            [("AUDIO", ".m4a")] = "audio/mp4",
            [("VOICE", ".ogg")] = "audio/ogg",
            [("VOICE", ".mp3")] = "audio/mpeg",
            [("VOICE", ".aac")] = "audio/aac",
            [("VOICE", ".amr")] = "audio/amr",
            [("VOICE", ".opus")] = "audio/opus",
            [("VOICE", ".wav")] = "audio/wav",
            [("VOICE", ".m4a")] = "audio/mp4",
            [("VIDEO", ".mp4")] = "video/mp4",
            [("VIDEO", ".3gp")] = "video/3gpp",
            [("VIDEO", ".mov")] = "video/quicktime"
        };

    public IReadOnlyCollection<string> TiposInfobip { get; } =
        ["IMAGE", "VIDEO", "AUDIO", "VOICE", "DOCUMENT"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;

        (string tipoMensaje, string? contenido, string? url) = mensaje.Type switch
        {
            "IMAGE" => (
                "imagen",
                mensaje.ImageMessageInfobip?.Caption,
                mensaje.ImageMessageInfobip?.Url),
            "DOCUMENT" => (
                "documento",
                mensaje.DocumentMessageInfobip?.Caption,
                mensaje.DocumentMessageInfobip?.Url),
            "AUDIO" => (
                "audio",
                mensaje.AudioMessageInfobip?.Caption,
                mensaje.AudioMessageInfobip?.Url),
            "VOICE" => (
                "audio",
                mensaje.VoiceMessageInfobip?.Caption,
                mensaje.VoiceMessageInfobip?.Url),
            "VIDEO" => (
                "video",
                mensaje.VideoMessageInfobip?.Caption,
                mensaje.VideoMessageInfobip?.Url),
            _ => throw new InvalidOperationException(
                $"El tipo Infobip '{mensaje.Type}' no lo atiende la conversion de medios.")
        };

        return ConvertirMedio(recepcion, tipoMensaje, contenido, mensaje.Type, url);
    }

    private static ResultadoConversionMensajeEntranteInfobip ConvertirMedio(
        WebhookReceiptInfobip recepcion,
        string tipoMensaje,
        string? contenido,
        string tipoInfobip,
        string? url)
    {
        if (string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                $"El tipo Infobip '{tipoInfobip}' no contiene una URL absoluta valida.");
        }

        string extension = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(extension)
            || !TiposContenido.TryGetValue((tipoInfobip, extension), out string? tipoContenido))
        {
            if (!MimePorDefecto.TryGetValue(tipoInfobip, out tipoContenido))
            {
                return ResultadoConversionMensajeEntranteInfobip.Fallo(
                    $"El tipo Infobip '{tipoInfobip}' no tiene un MIME por defecto.");
            }
        }

        DTOArchivoMensaje archivo = new()
        {
            NombreArchivo = Path.GetFileName(uri.AbsolutePath),
            TipoContenido = tipoContenido,
            UbicacionArchivo = url,
            ProveedorAlmacenamiento = "infobip",
            IdentificadorExternoArchivo = recepcion.MessageId
        };

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                tipoMensaje,
                contenido,
                [archivo]));
    }
}
