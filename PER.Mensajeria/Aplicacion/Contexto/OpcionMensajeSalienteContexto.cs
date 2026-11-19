namespace PER.Mensajeria.Aplicacion.Contexto;

/// <summary>Seccion es nula en los botones.</summary>
public class OpcionMensajeSalienteContexto
{
    public int Orden { get; set; }
    public string? Seccion { get; set; }
    public string Identificador { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
}
