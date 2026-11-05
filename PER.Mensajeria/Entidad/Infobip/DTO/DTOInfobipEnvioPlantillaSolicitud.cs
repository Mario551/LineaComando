using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.Infobip.DTO;

/// <summary>
/// Cuerpo de la solicitud de plantilla de WhatsApp. A diferencia del resto de
/// mensajes, Infobip recibe una lista <c>messages</c>.
/// </summary>
public class DTOInfobipEnvioPlantillaSolicitud
{
    [JsonPropertyName("messages")]
    public List<DTOInfobipMensajePlantillaSolicitud> Messages { get; set; } = [];
}

/// <summary>Mensaje de plantilla dentro de la lista <c>messages</c>.</summary>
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

/// <summary>Contenido de una plantilla aprobada por Meta.</summary>
public class DTOInfobipContenidoPlantilla
{
    [JsonPropertyName("templateName")]
    public string TemplateName { get; set; } = string.Empty;

    [JsonPropertyName("templateData")]
    public DTOInfobipDatosPlantilla TemplateData { get; set; } = new();

    [JsonPropertyName("language")]
    public string Language { get; set; } = string.Empty;
}

/// <summary>Datos con los que se rellenan las secciones de la plantilla.</summary>
public class DTOInfobipDatosPlantilla
{
    [JsonPropertyName("body")]
    public DTOInfobipCuerpoPlantilla Body { get; set; } = new();
}

/// <summary>Marcadores del cuerpo de la plantilla, en orden.</summary>
public class DTOInfobipCuerpoPlantilla
{
    [JsonPropertyName("placeholders")]
    public List<string> Placeholders { get; set; } = [];
}
