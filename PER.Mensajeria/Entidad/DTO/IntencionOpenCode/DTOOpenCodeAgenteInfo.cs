using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.DTO.IntencionOpenCode;

public class DTOOpenCodeAgenteInfo
{
    [JsonPropertyName("name")]
    public string Nombre { get; set; } = string.Empty;

    [JsonPropertyName("model")]
    public DTOOpenCodeModeloAgenteInfo? Modelo { get; set; }
}

public class DTOOpenCodeModeloAgenteInfo
{
    [JsonPropertyName("providerID")]
    public string ProveedorID { get; set; } = string.Empty;

    [JsonPropertyName("modelID")]
    public string ModeloID { get; set; } = string.Empty;
}
