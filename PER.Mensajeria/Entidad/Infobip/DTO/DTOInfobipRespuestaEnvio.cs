using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOInfobipRespuestaEnvio
{
    [JsonPropertyName("to")]
    public string? To { get; set; }

    [JsonPropertyName("messageCount")]
    public int? MessageCount { get; set; }

    /// <summary>En los endpoints que devuelven un único mensaje.</summary>
    [JsonPropertyName("messageId")]
    public string? MessageId { get; set; }

    [JsonPropertyName("status")]
    public DTOInfobipEstadoEnvio? Status { get; set; }

    /// <summary>En los endpoints que responden con lista, como el de plantillas.</summary>
    [JsonPropertyName("messages")]
    public List<DTOInfobipMensajeRespuestaEnvio>? Messages { get; set; }

    /// <summary>De la raíz o de Messages.</summary>
    [JsonIgnore]
    public string? MessageIdEfectivo =>
        !string.IsNullOrWhiteSpace(MessageId)
            ? MessageId
            : Messages?
                .FirstOrDefault(mensaje => !string.IsNullOrWhiteSpace(mensaje.MessageId))
                ?.MessageId;

    /// <summary>De la raíz o de Messages.</summary>
    [JsonIgnore]
    public DTOInfobipEstadoEnvio? StatusEfectivo =>
        Status ?? Messages?.FirstOrDefault(mensaje => mensaje.Status is not null)?.Status;
}

public class DTOInfobipMensajeRespuestaEnvio
{
    [JsonPropertyName("messageId")]
    public string? MessageId { get; set; }

    [JsonPropertyName("status")]
    public DTOInfobipEstadoEnvio? Status { get; set; }
}
