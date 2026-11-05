using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOInfobipRespuestaEnvio
{
    [JsonPropertyName("to")]
    public string? To { get; set; }

    [JsonPropertyName("messageCount")]
    public int? MessageCount { get; set; }

    /// <summary>
    /// Identificador del mensaje en las respuestas de los endpoints que devuelven
    /// un unico mensaje (texto, medios, interactivos, etc.).
    /// </summary>
    [JsonPropertyName("messageId")]
    public string? MessageId { get; set; }

    [JsonPropertyName("status")]
    public DTOInfobipEstadoEnvio? Status { get; set; }

    /// <summary>
    /// Mensajes devueltos por los endpoints que responden con una lista, como el
    /// de plantillas. El <c>messageId</c> de cada plantilla viaja aqui.
    /// </summary>
    [JsonPropertyName("messages")]
    public List<DTOInfobipMensajeRespuestaEnvio>? Messages { get; set; }

    /// <summary>
    /// Identificador del mensaje, tanto si Infobip lo devuelve en la raiz como si
    /// viene dentro de <see cref="Messages"/>.
    /// </summary>
    [JsonIgnore]
    public string? MessageIdEfectivo =>
        !string.IsNullOrWhiteSpace(MessageId)
            ? MessageId
            : Messages?
                .FirstOrDefault(mensaje => !string.IsNullOrWhiteSpace(mensaje.MessageId))
                ?.MessageId;

    /// <summary>
    /// Estado del mensaje, tanto si Infobip lo devuelve en la raiz como si viene
    /// dentro de <see cref="Messages"/>.
    /// </summary>
    [JsonIgnore]
    public DTOInfobipEstadoEnvio? StatusEfectivo =>
        Status ?? Messages?.FirstOrDefault(mensaje => mensaje.Status is not null)?.Status;
}

/// <summary>Mensaje devuelto dentro de la lista <c>messages</c> de Infobip.</summary>
public class DTOInfobipMensajeRespuestaEnvio
{
    [JsonPropertyName("messageId")]
    public string? MessageId { get; set; }

    [JsonPropertyName("status")]
    public DTOInfobipEstadoEnvio? Status { get; set; }
}
