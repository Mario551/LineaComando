using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Convierte la respuesta de autenticacion en hilo. El hash de la passkey solo se
/// conserva en el DTO, nunca en el contenido legible del mensaje.
/// </summary>
public class ConversionAutenticacionInfobip : IEstrategiaConversionMensajeInfobip
{
    public IReadOnlyCollection<string> TiposInfobip { get; } =
        ["INTERACTIVE_IN_THREAD_AUTHENTICATION_REPLY"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        InThreadAuthenticationReplyMessageInfobip? autenticacion =
            mensaje.InThreadAuthenticationReplyMessageInfobip;

        if (autenticacion is null)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion INTERACTIVE_IN_THREAD_AUTHENTICATION_REPLY no contiene su detalle persistido.");
        }

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensajeConstante.Autenticacion,
                autenticacion.Status,
                [],
                autenticacion: new DTOAutenticacionMensaje
                {
                    Estado = autenticacion.Status,
                    HashPasskey = autenticacion.BusinessScopedPasskeyHash
                }));
    }
}
