namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Resultado de pedir a un proveedor la URL de una referencia multimedia.
/// </summary>
public sealed class UrlMultimedia
{
    /// <summary>Indica si la URL se pudo resolver.</summary>
    public bool Disponible { get; set; }

    /// <summary>URL absoluta que usara el canal para enviar el medio.</summary>
    public string? Url { get; set; }

    /// <summary>Momento a partir del cual la URL deja de ser valida, si se conoce.</summary>
    public DateTimeOffset? CaducaEn { get; set; }

    /// <summary>Tamano del archivo en bytes, si se conoce.</summary>
    public long? TamanoBytes { get; set; }

    /// <summary>Motivo por el que la URL no esta disponible.</summary>
    public string? Motivo { get; set; }

    /// <summary>Crea un resultado disponible con su URL.</summary>
    public static UrlMultimedia Correcta(
        string url,
        DateTimeOffset? caducaEn = null,
        long? tamanoBytes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        return new UrlMultimedia
        {
            Disponible = true,
            Url = url,
            CaducaEn = caducaEn,
            TamanoBytes = tamanoBytes
        };
    }

    /// <summary>Crea un resultado no disponible con su motivo.</summary>
    public static UrlMultimedia NoDisponible(string motivo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        return new UrlMultimedia
        {
            Disponible = false,
            Motivo = motivo
        };
    }
}
