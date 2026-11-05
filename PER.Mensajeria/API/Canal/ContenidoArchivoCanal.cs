namespace PER.Mensajeria.API.Canal;

/// <summary>Contenido descargado de un archivo de un canal.</summary>
public sealed class ContenidoArchivoCanal
{
    public required byte[] Contenido { get; init; }

    /// <summary>Tipo MIME real informado por el canal, si lo trae.</summary>
    public string? TipoContenido { get; init; }

    public long TamanoBytes => Contenido.LongLength;
}
