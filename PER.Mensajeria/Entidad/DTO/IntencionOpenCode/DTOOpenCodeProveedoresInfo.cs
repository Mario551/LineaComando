using System.Text.Json.Serialization;

namespace PER.Mensajeria.Entidad.DTO.IntencionOpenCode;

public class DTOOpenCodeProveedoresInfo
{
    [JsonPropertyName("all")]
    public List<DTOOpenCodeProveedorInfo> Todos { get; set; } = [];

    [JsonPropertyName("default")]
    public Dictionary<string, string> Predeterminados { get; set; } = [];
}

public class DTOOpenCodeProveedorInfo
{
    [JsonPropertyName("id")]
    public string ID { get; set; } = string.Empty;

    [JsonPropertyName("models")]
    public Dictionary<string, DTOOpenCodeModeloProveedorInfo> Modelos { get; set; } = [];
}

public class DTOOpenCodeModeloProveedorInfo
{
    [JsonPropertyName("limit")]
    public DTOOpenCodeLimiteModeloInfo? Limite { get; set; }
}

public class DTOOpenCodeLimiteModeloInfo
{
    [JsonPropertyName("context")]
    public int? Contexto { get; set; }
}
