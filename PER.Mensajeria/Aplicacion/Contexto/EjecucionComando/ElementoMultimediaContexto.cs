namespace PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;

public sealed class ElementoMultimediaContexto
{
    public int Orden { get; init; }
    public string Identificador { get; init; } = string.Empty;
    public string TipoMensaje { get; init; } = string.Empty;
    public string Mime { get; init; } = string.Empty;
    public string Extension { get; init; } = string.Empty;
    public string Proveedor { get; init; } = string.Empty;
    public string Clave { get; init; } = string.Empty;
    public string? NombreArchivo { get; init; }
    public long? TamanoBytes { get; init; }
    public string? Pie { get; init; }
    public DateTimeOffset? VigenteHasta { get; init; }
}
