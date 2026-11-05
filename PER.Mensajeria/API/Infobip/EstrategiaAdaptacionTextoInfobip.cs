using System.Globalization;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

/// <summary>
/// Mensajes de texto plano.
/// </summary>
public sealed class EstrategiaAdaptacionTextoInfobip :
    IEstrategiaAdaptacionSalidaInfobip
{
    public IReadOnlyCollection<string> TiposMensaje { get; } = ["texto"];

    public DTOResultadoAdaptacionEnvioInfobip Adaptar(DTOEnvioMensajePendiente mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        if (string.IsNullOrWhiteSpace(mensaje.Mensaje.Contenido))
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "El mensaje de texto no contiene texto para enviar.");
        }

        if (mensaje.Mensaje.Archivos.Count > 0)
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "El mensaje de texto no puede contener archivos.");
        }

        DTOInfobipEnvioTextoSolicitud cuerpo = new()
        {
            From = mensaje.Cuenta,
            To = mensaje.IdentificadorDestinatario,
            CallbackData = mensaje.IDEnvioMensaje.ToString(CultureInfo.InvariantCulture),
            Content = new DTOInfobipContenidoTexto
            {
                Text = mensaje.Mensaje.Contenido
            }
        };

        return ResultadoAdaptacionInfobip.Exito("/whatsapp/1/message/text", cuerpo);
    }
}
