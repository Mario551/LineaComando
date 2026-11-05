using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOInfobipContenidoBotones
{
    [JsonPropertyName("body")]
    public DTOInfobipContenidoTexto Body { get; set; } = new();

    [JsonPropertyName("action")]
    public DTOInfobipAccionBotones Action { get; set; } = new();

    [JsonPropertyName("header")]
    public DTOInfobipEncabezadoTexto? Header { get; set; }

    [JsonPropertyName("footer")]
    public DTOInfobipPieTexto? Footer { get; set; }
}
