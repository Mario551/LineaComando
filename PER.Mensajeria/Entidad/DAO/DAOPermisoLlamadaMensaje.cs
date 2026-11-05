namespace PER.Mensajeria.Entidad.DAO;

public class DAOPermisoLlamadaMensaje
{
    public long ID { get; set; }
    public long IDMensaje { get; set; }
    public string Respuesta { get; set; } = string.Empty;
    public DateTime? FechaExpiracion { get; set; }
}
