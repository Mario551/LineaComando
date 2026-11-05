using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.DTO.IntencionOpenCode;

/// <summary>
/// Parte de entrada de un mensaje de OpenCode. Para texto se envia
/// <c>type=text</c> con <c>text</c>; para medios se envia <c>type=file</c> con
/// <c>mime</c>, <c>url</c> (data URL) y <c>filename</c>.
/// </summary>
public class DTOOpenCodeParteEntrada
{
    [JsonPropertyName("type")]
    public string Tipo { get; set; } = "text";

    [JsonPropertyName("text")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Texto { get; set; } = string.Empty;

    [JsonPropertyName("mime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Mime { get; set; }

    [JsonPropertyName("url")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Url { get; set; }

    [JsonPropertyName("filename")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NombreArchivo { get; set; }
}
