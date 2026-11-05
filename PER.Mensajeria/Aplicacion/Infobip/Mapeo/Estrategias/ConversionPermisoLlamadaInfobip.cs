using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Convierte la respuesta del usuario a una solicitud de permiso de llamada.
/// </summary>
public class ConversionPermisoLlamadaInfobip : IEstrategiaConversionMensajeInfobip
{
    public IReadOnlyCollection<string> TiposInfobip { get; } =
        ["INTERACTIVE_CALL_PERMISSION_REPLY"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        CallPermissionReplyMessageInfobip? permiso =
            mensaje.CallPermissionReplyMessageInfobip;

        if (permiso is null)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion INTERACTIVE_CALL_PERMISSION_REPLY no contiene su detalle persistido.");
        }

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensajeConstante.PermisoLlamada,
                permiso.Response,
                [],
                permisoLlamada: new DTOPermisoLlamadaMensaje
                {
                    Respuesta = permiso.Response,
                    FechaExpiracion = permiso.ExpirationTimestamp
                }));
    }
}
