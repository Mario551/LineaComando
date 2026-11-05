using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOInfobipEncabezadoTexto
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "TEXT";

    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;
}
