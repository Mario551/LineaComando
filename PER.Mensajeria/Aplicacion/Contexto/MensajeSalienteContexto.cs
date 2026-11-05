using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.Contexto;

public class MensajeSalienteContexto
{
    public string TipoMensaje { get; set; } = string.Empty;
    public string? TelefonoOrigen { get; set; }
    public string? TelefonoDestino { get; set; }
    public string? Contenido { get; set; }
    public DateTime FechaMensaje { get; set; }

    /// <summary>Identificador del elemento multimedia elegido por la IA, si aplica.</summary>
    public string? IdentificadorMultimedia { get; set; }

    /// <summary>Comentario que la IA acompana al elemento multimedia, si lo hay.</summary>
    public string? ComentarioMultimedia { get; set; }

    public List<ArchivoMensajeContexto> Archivos { get; set; } = [];
    public MensajeInteractivoSalienteContexto? Interactivo { get; set; }
    public List<OpcionMensajeSalienteContexto> Opciones { get; set; } = [];
    public List<DTOContactoMensaje> Contactos { get; set; } = [];
}
