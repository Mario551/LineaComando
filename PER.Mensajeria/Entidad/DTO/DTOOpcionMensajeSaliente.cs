namespace PER.Mensajeria.Entidad.DTO;

public class DTOOpcionMensajeSaliente
{
    public int Orden { get; set; }
    public string? Seccion { get; set; }
    public string Identificador { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
}
