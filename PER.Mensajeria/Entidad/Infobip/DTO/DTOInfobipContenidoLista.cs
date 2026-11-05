using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOInfobipContenidoLista
{
    [JsonPropertyName("body")]
    public DTOInfobipContenidoTexto Body { get; set; } = new();

    [JsonPropertyName("action")]
    public DTOInfobipAccionLista Action { get; set; } = new();

    [JsonPropertyName("header")]
    public DTOInfobipEncabezadoTexto? Header { get; set; }

    [JsonPropertyName("footer")]
    public DTOInfobipPieTexto? Footer { get; set; }
}
