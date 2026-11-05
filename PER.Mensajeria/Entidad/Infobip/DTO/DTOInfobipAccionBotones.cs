using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOInfobipAccionBotones
{
    [JsonPropertyName("buttons")]
    public List<DTOInfobipBotonInteractivo> Buttons { get; set; } = [];
}
