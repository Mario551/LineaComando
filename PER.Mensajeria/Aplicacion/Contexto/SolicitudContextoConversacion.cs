namespace PER.Mensajeria.Aplicacion.Contexto;

using PER.Mensajeria.Entidad.DTO;

public class SolicitudContextoConversacion
{
    public long IDProcesamientoInternoMensaje { get; set; }
    public IReadOnlyList<long> IDsProcesamientosInternosMensaje { get; set; } = [];
    public long IDMensaje { get; set; }
    public long IDConversacion { get; set; }
    public long IDLineaConversacion { get; set; }
    public long IDCuentaCanal { get; set; }
    public string TipoMensaje { get; set; } = string.Empty;
    public string? TelefonoOrigen { get; set; }
    public string? TelefonoDestino { get; set; }
    public string? Contenido { get; set; }
    public string? IdentificadorExternoMensaje { get; set; }
    public long? IDMensajeReferido { get; set; }
    public string? IdentificadorExternoMensajeReferido { get; set; }
    public MensajeReferidoContexto? MensajeReferido { get; set; }
    public DateTime FechaMensaje { get; set; }
    public List<ArchivoMensajeContexto> Archivos { get; set; } = [];
    public List<DTOContactoMensaje> Contactos { get; set; } = [];
    public DTORespuestaInteractivaMensaje? RespuestaInteractiva { get; set; }
    public List<DTOCampoFormularioMensaje> CamposFormulario { get; set; } = [];
    public DTOPedidoMensaje? Pedido { get; set; }
    public DTOConfirmacionPagoMensaje? ConfirmacionPago { get; set; }
    public DTOPermisoLlamadaMensaje? PermisoLlamada { get; set; }
    public DTOAutenticacionMensaje? Autenticacion { get; set; }
    public IReadOnlyList<MensajeEntranteContexto> MensajesEntrantes { get; set; } = [];
}
