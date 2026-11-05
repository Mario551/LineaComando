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
        List<DTODatoProveedor>? datosProveedor = null,
        List<DTOContactoMensaje>? contactos = null,
        DTORespuestaInteractivaMensaje? respuestaInteractiva = null,
        List<DTOCampoFormularioMensaje>? camposFormulario = null,
        DTOPedidoMensaje? pedido = null,
        DTOConfirmacionPagoMensaje? confirmacionPago = null,
        DTOPermisoLlamadaMensaje? permisoLlamada = null,
        DTOAutenticacionMensaje? autenticacion = null)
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
                IdentificadorExternoMensajeReferido = ObtenerIdentificadorExternoMensajeReferido(recepcion),
                FechaMensaje = recepcion.ReceivedAt,
                Archivos = archivos,
                DatosProveedor = datosProveedor ?? [],
                Contactos = contactos ?? [],
                RespuestaInteractiva = respuestaInteractiva,
                CamposFormulario = camposFormulario ?? [],
                Pedido = pedido,
                ConfirmacionPago = confirmacionPago,
                PermisoLlamada = permisoLlamada,
                Autenticacion = autenticacion
            }
        };
    }

    /// <summary>
    /// Obtiene el identificador del mensaje que el usuario cito, pulso o selecciono
    /// cuando el webhook trae <c>message.context.id</c>. Las estrategias futuras deben
    /// reutilizar este metodo.
    /// </summary>
    public static string? ObtenerIdentificadorExternoMensajeReferido(
        WebhookReceiptInfobip recepcion)
    {
        string? identificador = recepcion.InboundMessageInfobip?.MessageContextInfobip?.Id;

        return string.IsNullOrWhiteSpace(identificador)
            ? null
            : identificador;
    }
}
