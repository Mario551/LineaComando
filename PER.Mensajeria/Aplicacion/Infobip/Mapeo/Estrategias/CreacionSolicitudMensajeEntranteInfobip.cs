using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Construye la solicitud generica de mensaje entrante a partir del webhook de
/// Infobip. Todas las estrategias comparten esta forma.
/// </summary>
internal static class CreacionSolicitudMensajeEntranteInfobip
{
    public static DTORegistrarMensajeEntranteSolicitud Crear(
        WebhookReceiptInfobip recepcion,
        string tipoMensaje,
        string? contenido,
        List<DTOArchivoMensaje> archivos,
        List<DTODatoProveedor>? datosProveedor = null)
    {
        return new DTORegistrarMensajeEntranteSolicitud
        {
            Mensaje = new DTOMensajeEntrante
            {
                Canal = recepcion.IntegrationType.Trim().ToLowerInvariant(),
                Cuenta = recepcion.To,
                IdentificadorParticipante = recepcion.From,
                TipoParticipante = "telefono",
                TipoMensaje = tipoMensaje,
                TelefonoOrigen = recepcion.From,
                TelefonoDestino = recepcion.To,
                Contenido = contenido,
                IdentificadorExternoMensaje = recepcion.MessageId,
                FechaMensaje = recepcion.ReceivedAt,
                Archivos = archivos,
                DatosProveedor = datosProveedor ?? []
            }
        };
    }
}
