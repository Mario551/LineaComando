using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOInfobipInformesEntrega
{
    [JsonPropertyName("results")]
    public List<DTOInfobipInformeEntrega>? Results { get; set; }

    [JsonPropertyName("messageCount")]
    public int? MessageCount { get; set; }
}
