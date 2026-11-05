namespace PER.Mensajeria.Aplicacion.Contexto;

/// <summary>
/// Una opcion de un mensaje interactivo saliente. En los botones
/// <see cref="Seccion"/> es nula; en las listas lleva el titulo de su seccion.
/// </summary>
public class OpcionMensajeSalienteContexto
{
    public int Orden { get; set; }
    public string? Seccion { get; set; }
    public string Identificador { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
}
