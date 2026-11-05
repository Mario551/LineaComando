namespace PER.Mensajeria.Entidad.DAO;

public class DAOContacto
{
    public long ID { get; set; }
    public long IDMensaje { get; set; }
    public int Orden { get; set; }
    public string? NombreFormateado { get; set; }
    public string? Nombres { get; set; }
    public string? Apellidos { get; set; }
    public string? Organizacion { get; set; }
    public string? Departamento { get; set; }
    public string? Cargo { get; set; }
    public DateOnly? FechaNacimiento { get; set; }
    public List<DAODatoContacto> Datos { get; set; } = [];
    public List<DAODireccionContacto> Direcciones { get; set; } = [];
}
