namespace PER.Mensajeria.Core.Multimedia;

public sealed class UrlMultimedia
{
    public bool Disponible { get; set; }

    public string? Url { get; set; }

    public DateTimeOffset? CaducaEn { get; set; }

    public long? TamanoBytes { get; set; }

    public string? Motivo { get; set; }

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
