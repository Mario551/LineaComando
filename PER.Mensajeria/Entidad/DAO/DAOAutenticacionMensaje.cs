namespace PER.Mensajeria.Entidad.DAO;

public class DAOAutenticacionMensaje
{
    public long ID { get; set; }
    public long IDMensaje { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string? HashPasskey { get; set; }
}
