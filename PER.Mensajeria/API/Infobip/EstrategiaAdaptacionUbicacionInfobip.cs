using System.Globalization;
using System.Text.Json;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

/// <summary>
/// Mensajes de ubicacion; el contenido llega como JSON con las coordenadas.
/// </summary>
public sealed class EstrategiaAdaptacionUbicacionInfobip :
    IEstrategiaAdaptacionSalidaInfobip
{
    public IReadOnlyCollection<string> TiposMensaje { get; } = ["ubicacion"];

    public DTOResultadoAdaptacionEnvioInfobip Adaptar(DTOEnvioMensajePendiente mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        if (string.IsNullOrWhiteSpace(mensaje.Mensaje.Contenido))
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "El mensaje de ubicación no contiene coordenadas.");
        }

        if (mensaje.Mensaje.Archivos.Count > 0)
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "El mensaje de ubicación no puede contener archivos.");
        }

        DTOInfobipContenidoUbicacion? ubicacion;

        try
        {
            ubicacion = JsonSerializer.Deserialize<DTOInfobipContenidoUbicacion>(
                mensaje.Mensaje.Contenido,
                InfobipSerializacion.Opciones);
        }
        catch (JsonException excepcion)
        {
            return ResultadoAdaptacionInfobip.Fallo(
                $"El contenido de ubicación no es JSON válido: {excepcion.Message}");
        }

        if (ubicacion?.Latitude is null
            || ubicacion.Longitude is null
            || ubicacion.Latitude is < -90 or > 90
            || ubicacion.Longitude is < -180 or > 180)
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "Las coordenadas del mensaje de ubicación no son válidas.");
        }

        DTOInfobipEnvioUbicacionSolicitud cuerpo = new()
        {
            From = mensaje.Cuenta,
            To = mensaje.IdentificadorDestinatario,
            CallbackData = mensaje.IDEnvioMensaje.ToString(CultureInfo.InvariantCulture),
            Content = ubicacion
        };

        return ResultadoAdaptacionInfobip.Exito("/whatsapp/1/message/location", cuerpo);
    }
}
