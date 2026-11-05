namespace PER.Mensajeria.Entidad.DAO;

public class DAODireccionContacto
{
    public long ID { get; set; }
    public long IDContacto { get; set; }
    public int Orden { get; set; }
    public string? Etiqueta { get; set; }
    public string? Calle { get; set; }
    public string? Ciudad { get; set; }
    public string? DepartamentoEstado { get; set; }
    public string? CodigoPostal { get; set; }
    public string? Pais { get; set; }
    public string? CodigoPais { get; set; }
}
