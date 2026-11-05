using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOInfobipInformeEntrega
{
    [JsonPropertyName("bulkId")]
    public string? BulkId { get; set; }

    [JsonPropertyName("price")]
    public DTOInfobipMessagePrice? Price { get; set; }

    [JsonPropertyName("status")]
    public DTOInfobipEstadoEnvio? Status { get; set; }

    [JsonPropertyName("error")]
    public DTOInfobipErrorInformeEntrega? Error { get; set; }

    [JsonPropertyName("messageId")]
    public string? MessageId { get; set; }

    [JsonPropertyName("doneAt")]
    public string? DoneAt { get; set; }

    [JsonPropertyName("sentAt")]
    public string? SentAt { get; set; }

    [JsonPropertyName("messageCount")]
    public int? MessageCount { get; set; }

    [JsonPropertyName("callbackData")]
    public string? CallbackData { get; set; }

    [JsonPropertyName("to")]
    public string? To { get; set; }

    [JsonPropertyName("channel")]
    public string? Channel { get; set; }

    [JsonPropertyName("contact")]
    public DTOInfobipContactProfile? Contact { get; set; }
}
