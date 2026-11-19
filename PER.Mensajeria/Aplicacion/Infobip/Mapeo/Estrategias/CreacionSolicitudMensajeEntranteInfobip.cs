using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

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

    /// <summary>Desde message.context.id; las estrategias nuevas deben reutilizarlo.</summary>
    public static string? ObtenerIdentificadorExternoMensajeReferido(
        WebhookReceiptInfobip recepcion)
    {
        string? identificador = recepcion.InboundMessageInfobip?.MessageContextInfobip?.Id;

        return string.IsNullOrWhiteSpace(identificador)
            ? null
            : identificador;
    }
}
