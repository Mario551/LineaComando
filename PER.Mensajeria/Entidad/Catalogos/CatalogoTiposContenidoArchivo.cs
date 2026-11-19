namespace PER.Mensajeria.Entidad.Catalogos;

public sealed record TipoContenidoArchivo(string Mime, string Descripcion);

/// <summary>Lo usan la siembra del esquema y las validaciones de la aplicación.</summary>
public static class CatalogoTiposContenidoArchivo
{
    private static readonly HashSet<string> Mimes = new(StringComparer.OrdinalIgnoreCase);

    static CatalogoTiposContenidoArchivo()
    {
        foreach (TipoContenidoArchivo tipo in Tipos)
        {
            Mimes.Add(tipo.Mime);
        }
    }

    public static IReadOnlyList<TipoContenidoArchivo> Tipos { get; } =
    [
        new("image/jpeg", "Imagen JPEG"),
        new("image/png", "Imagen PNG"),
        new("image/gif", "Imagen GIF"),
        new("image/webp", "Imagen WebP"),
        new("application/pdf", "Documento PDF"),
        new("text/plain", "Texto plano"),
        new("text/csv", "Valores separados por comas"),
        new("application/msword", "Documento Word"),
        new("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "Documento Word Open XML"),
        new("application/vnd.ms-excel", "Hoja de calculo Excel"),
        new("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Hoja de calculo Excel Open XML"),
        new("application/vnd.ms-powerpoint", "Presentacion PowerPoint"),
        new("application/vnd.openxmlformats-officedocument.presentationml.presentation", "Presentacion PowerPoint Open XML"),
        new("audio/ogg", "Audio OGG"),
        new("audio/mpeg", "Audio MPEG"),
        new("audio/aac", "Audio AAC"),
        new("audio/amr", "Audio AMR"),
        new("audio/opus", "Audio Opus"),
        new("audio/wav", "Audio WAV"),
        new("audio/mp4", "Audio MP4"),
        new("video/mp4", "Video MP4"),
        new("video/3gpp", "Video 3GPP"),
        new("video/quicktime", "Video QuickTime"),
        new("application/octet-stream", "Archivo binario")
    ];

    /// <summary>Sin distinguir mayúsculas.</summary>
    public static bool Contiene(string mime)
    {
        return !string.IsNullOrWhiteSpace(mime) && Mimes.Contains(mime);
    }
}
