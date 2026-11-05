namespace PER.Mensajeria.Entidad.DTO.IntencionOpenRouter;

using System.Text.Json.Serialization;

/// <summary>
/// Parte del contenido de un mensaje OpenRouter. Un mensaje sin medios sigue
/// enviando <c>content</c> como texto plano; cuando lleva medios se envia como
/// lista de partes.
/// </summary>
public sealed class DTOOpenRouterParteContenido
{
    [JsonPropertyName("type")]
    public string Tipo { get; set; } = "text";

    [JsonPropertyName("text")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Texto { get; set; }

    [JsonPropertyName("image_url")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DTOOpenRouterImagenUrl? ImagenUrl { get; set; }

    [JsonPropertyName("input_audio")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DTOOpenRouterAudioEntrada? AudioEntrada { get; set; }

    [JsonPropertyName("video_url")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DTOOpenRouterVideoUrl? VideoUrl { get; set; }
}

public sealed class DTOOpenRouterImagenUrl
{
    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;
}

public sealed class DTOOpenRouterAudioEntrada
{
    [JsonPropertyName("data")]
    public string Datos { get; set; } = string.Empty;

    [JsonPropertyName("format")]
    public string Formato { get; set; } = string.Empty;
}

public sealed class DTOOpenRouterVideoUrl
{
    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;
}
