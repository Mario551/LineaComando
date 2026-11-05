namespace PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;

public class OpcionRegistrarMensajeSalida
{
    public int Orden { get; set; }
    public string? Seccion { get; set; }
    public string Identificador { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
}
