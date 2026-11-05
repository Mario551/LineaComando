using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOInfobipContenidoContacto
{
    [JsonPropertyName("contacts")]
    public List<DTOInfobipSharedContact> Contacts { get; set; } = [];
}
