using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;

public class SolicitudRegistrarMensajeSalida
{
    public long IDConversacion { get; set; }
    public long IDLineaConversacion { get; set; }
    public string TipoMensaje { get; set; } = string.Empty;
    public string? TelefonoOrigen { get; set; }
    public string? TelefonoDestino { get; set; }
    public string? Contenido { get; set; }
    public DateTime FechaMensaje { get; set; }
    public List<ArchivoRegistrarMensajeSalida> Archivos { get; set; } = [];
    public InteractivoRegistrarMensajeSalida? Interactivo { get; set; }
    public List<OpcionRegistrarMensajeSalida> Opciones { get; set; } = [];
    public List<DTOContactoMensaje> Contactos { get; set; } = [];
}
