namespace PER.Mensajeria.Entidad.DAO;

public class DAOCampoFormularioMensaje
{
    public long ID { get; set; }
    public long IDMensaje { get; set; }
    public int Orden { get; set; }
    public string Ruta { get; set; } = string.Empty;
    public string? Valor { get; set; }
}
