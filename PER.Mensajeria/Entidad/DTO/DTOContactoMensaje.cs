namespace PER.Mensajeria.Entidad.DTO;

public class DTOContactoMensaje
{
    public int Orden { get; set; }
    public string? NombreFormateado { get; set; }
    public string? Nombres { get; set; }
    public string? Apellidos { get; set; }
    public string? Organizacion { get; set; }
    public string? Departamento { get; set; }
    public string? Cargo { get; set; }
    public DateOnly? FechaNacimiento { get; set; }
    public List<DTODatoContactoMensaje> Datos { get; set; } = [];
    public List<DTODireccionContactoMensaje> Direcciones { get; set; } = [];
}
