using System.Text.Json;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

public class ConversionUbicacionInfobip : IEstrategiaConversionMensajeInfobip
{
    public IReadOnlyCollection<string> TiposInfobip { get; } = ["LOCATION"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        LocationMessageInfobip? ubicacion = mensaje.LocationMessageInfobip;
        if (ubicacion is null)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion LOCATION no contiene su detalle persistido.");
        }

        if (ubicacion.Latitude == 0 && ubicacion.Longitude == 0)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion LOCATION no contiene coordenadas.");
        }

        string contenido = JsonSerializer.Serialize(new
        {
            ubicacion.Latitude,
            ubicacion.Longitude,
            ubicacion.Address,
            ubicacion.Name,
            ubicacion.Url
        });

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                "ubicacion",
                contenido,
                []));
    }
}
