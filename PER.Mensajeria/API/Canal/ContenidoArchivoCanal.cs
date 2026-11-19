namespace PER.Mensajeria.API.Canal;

public sealed class ContenidoArchivoCanal
{
    public required byte[] Contenido { get; init; }

    public string? TipoContenido { get; init; }

    public long TamanoBytes => Contenido.LongLength;
}
