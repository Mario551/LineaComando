namespace PER.Mensajeria.Entidad.DAO;

public class DAOOpcionMensaje
{
    public long ID { get; set; }
    public long IDMensaje { get; set; }
    public int Orden { get; set; }
    public string? Seccion { get; set; }
    public string Identificador { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
}
