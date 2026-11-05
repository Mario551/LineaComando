using System.Text.Json.Serialization;
using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Tipo cerrado de contenido multimedia que un comando puede devolver. No se
/// representa con una cadena abierta para que el host y PER compartan exactamente
/// los mismos tipos admitidos.
/// </summary>
[JsonConverter(typeof(TipoContenidoMultimediaJsonConverter))]
public sealed class TipoContenidoMultimedia : IEquatable<TipoContenidoMultimedia>
{
    private static readonly IReadOnlyDictionary<string, TipoContenidoMultimedia> PorMime;

    static TipoContenidoMultimedia()
    {
        PorMime = Todos.ToDictionary(tipo => tipo.Mime, StringComparer.OrdinalIgnoreCase);
    }

    private TipoContenidoMultimedia(string mime, string tipoMensaje, string extension)
    {
        Mime = mime;
        TipoMensaje = tipoMensaje;
        Extension = extension;
    }

    /// <summary>MIME que se persiste y se usa en los mensajes.</summary>
    public string Mime { get; }

    /// <summary>Tipo de mensaje de <see cref="PER.Mensajeria.Core.Constante.TipoMensajeConstante"/>.</summary>
    public string TipoMensaje { get; }

    /// <summary>Extension de archivo sin punto (por ejemplo, <c>mp4</c>).</summary>
    public string Extension { get; }

    public static TipoContenidoMultimedia ImagenJpeg { get; } =
        new("image/jpeg", TipoMensajeConstante.Imagen, "jpeg");

    public static TipoContenidoMultimedia ImagenPng { get; } =
        new("image/png", TipoMensajeConstante.Imagen, "png");

    public static TipoContenidoMultimedia VideoMp4 { get; } =
        new("video/mp4", TipoMensajeConstante.Video, "mp4");

    public static TipoContenidoMultimedia Video3gpp { get; } =
        new("video/3gpp", TipoMensajeConstante.Video, "3gp");

    public static TipoContenidoMultimedia DocumentoPdf { get; } =
        new("application/pdf", TipoMensajeConstante.Documento, "pdf");

    public static TipoContenidoMultimedia DocumentoWord { get; } =
        new(
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            TipoMensajeConstante.Documento,
            "docx");

    public static TipoContenidoMultimedia DocumentoExcel { get; } =
        new(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            TipoMensajeConstante.Documento,
            "xlsx");

    public static TipoContenidoMultimedia DocumentoPowerPoint { get; } =
        new(
            "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            TipoMensajeConstante.Documento,
            "pptx");

    public static TipoContenidoMultimedia DocumentoTexto { get; } =
        new("text/plain", TipoMensajeConstante.Documento, "txt");

    /// <summary>Todos los tipos admitidos, en el orden en que se declaran.</summary>
    public static IReadOnlyList<TipoContenidoMultimedia> Todos { get; } =
    [
        ImagenJpeg,
        ImagenPng,
        VideoMp4,
        Video3gpp,
        DocumentoPdf,
        DocumentoWord,
        DocumentoExcel,
        DocumentoPowerPoint,
        DocumentoTexto
    ];

    /// <summary>Devuelve el tipo asociado al MIME indicado.</summary>
    /// <exception cref="ArgumentException">El MIME no está entre los tipos admitidos.</exception>
    public static TipoContenidoMultimedia DesdeMime(string mime)
    {
        if (TryDesdeMime(mime, out TipoContenidoMultimedia? tipo))
        {
            return tipo!;
        }

        throw new ArgumentException(
            $"El tipo de contenido multimedia '{mime}' no está admitido.",
            nameof(mime));
    }

    /// <summary>Intenta obtener el tipo asociado al MIME indicado.</summary>
    public static bool TryDesdeMime(string? mime, out TipoContenidoMultimedia? tipo)
    {
        if (string.IsNullOrWhiteSpace(mime))
        {
            tipo = null;
            return false;
        }

        return PorMime.TryGetValue(mime, out tipo);
    }

    public bool Equals(TipoContenidoMultimedia? other)
    {
        return other is not null
            && string.Equals(Mime, other.Mime, StringComparison.OrdinalIgnoreCase);
    }

    public override bool Equals(object? obj)
    {
        return obj is TipoContenidoMultimedia otro && Equals(otro);
    }

    public override int GetHashCode()
    {
        return StringComparer.OrdinalIgnoreCase.GetHashCode(Mime);
    }

    public override string ToString()
    {
        return Mime;
    }
}
