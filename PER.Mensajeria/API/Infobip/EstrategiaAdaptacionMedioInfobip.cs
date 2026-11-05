using System.Globalization;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

/// <summary>
/// Mensajes con un unico archivo multimedia.
/// </summary>
public sealed class EstrategiaAdaptacionMedioInfobip :
    IEstrategiaAdaptacionSalidaInfobip
{
    public IReadOnlyCollection<string> TiposMensaje { get; } =
    [
        "imagen",
        "audio",
        "video",
        "documento"
    ];

    public DTOResultadoAdaptacionEnvioInfobip Adaptar(DTOEnvioMensajePendiente mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        string tipoMensaje = mensaje.Mensaje.TipoMensaje;

        if (!TryObtenerFormato(tipoMensaje, out string? endpoint, out bool admiteCaption, out bool admiteNombre))
        {
            return ResultadoAdaptacionInfobip.Fallo(
                $"El tipo de mensaje '{tipoMensaje}' no está soportado por el adaptador Infobip.");
        }

        if (mensaje.Mensaje.Archivos.Count != 1)
        {
            return ResultadoAdaptacionInfobip.Fallo(
                $"El tipo '{tipoMensaje}' requiere exactamente un archivo.");
        }

        DTOArchivoMensaje archivo = mensaje.Mensaje.Archivos[0];
        if (!Uri.TryCreate(archivo.UbicacionArchivo, UriKind.Absolute, out Uri? uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            return ResultadoAdaptacionInfobip.Fallo(
                $"El archivo del tipo '{tipoMensaje}' debe tener una URL HTTPS absoluta.");
        }

        DTOInfobipEnvioMedioSolicitud cuerpo = new()
        {
            From = mensaje.Cuenta,
            To = mensaje.IdentificadorDestinatario,
            CallbackData = mensaje.IDEnvioMensaje.ToString(CultureInfo.InvariantCulture),
            Content = new DTOInfobipContenidoMedio
            {
                MediaUrl = uri.AbsoluteUri,
                Caption = admiteCaption && !string.IsNullOrWhiteSpace(mensaje.Mensaje.Contenido)
                    ? mensaje.Mensaje.Contenido
                    : null,
                Filename = admiteNombre && !string.IsNullOrWhiteSpace(archivo.NombreArchivo)
                    ? archivo.NombreArchivo
                    : null
            }
        };

        return ResultadoAdaptacionInfobip.Exito($"/whatsapp/1/message/{endpoint}", cuerpo);
    }

    private static bool TryObtenerFormato(
        string tipoMensaje,
        out string? endpoint,
        out bool admiteCaption,
        out bool admiteNombre)
    {
        switch (tipoMensaje)
        {
            case "imagen":
                endpoint = "image";
                admiteCaption = true;
                admiteNombre = false;
                return true;
            case "audio":
                endpoint = "audio";
                admiteCaption = false;
                admiteNombre = false;
                return true;
            case "video":
                endpoint = "video";
                admiteCaption = true;
                admiteNombre = false;
                return true;
            case "documento":
                endpoint = "document";
                admiteCaption = true;
                admiteNombre = true;
                return true;
            default:
                endpoint = null;
                admiteCaption = false;
                admiteNombre = false;
                return false;
        }
    }
}
