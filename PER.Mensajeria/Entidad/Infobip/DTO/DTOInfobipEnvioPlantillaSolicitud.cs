using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

/// <summary>A diferencia del resto, Infobip recibe una lista messages.</summary>
public class DTOInfobipEnvioPlantillaSolicitud
{
    [JsonPropertyName("messages")]
    public List<DTOInfobipMensajePlantillaSolicitud> Messages { get; set; } = [];
}

public class DTOInfobipMensajePlantillaSolicitud
{
    [JsonPropertyName("from")]
    public string From { get; set; } = string.Empty;

    [JsonPropertyName("to")]
    public string To { get; set; } = string.Empty;

    [JsonPropertyName("callbackData")]
    public string? CallbackData { get; set; }

    [JsonPropertyName("content")]
    public DTOInfobipContenidoPlantilla Content { get; set; } = new();
}

public class DTOInfobipContenidoPlantilla
{
    [JsonPropertyName("templateName")]
    public string TemplateName { get; set; } = string.Empty;

    [JsonPropertyName("templateData")]
    public DTOInfobipDatosPlantilla TemplateData { get; set; } = new();

    [JsonPropertyName("language")]
    public string Language { get; set; } = string.Empty;
}

public class DTOInfobipDatosPlantilla
{
    [JsonPropertyName("body")]
    public DTOInfobipCuerpoPlantilla Body { get; set; } = new();
}

public class DTOInfobipCuerpoPlantilla
{
    [JsonPropertyName("placeholders")]
    public List<string> Placeholders { get; set; } = [];
}
