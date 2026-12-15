using System.Text.Json;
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
    [JsonConverter(typeof(ConvertidorEnteroPositivoNullableFlexible))]
    [JsonPropertyName("context")]
    public int? Contexto { get; set; }
}

internal sealed class ConvertidorEnteroPositivoNullableFlexible
    : JsonConverter<int?>
{
    public override int? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;
            case JsonTokenType.Number:
                if (reader.TryGetInt32(out int entero))
                {
                    return entero > 0 ? entero : null;
                }

                if (reader.TryGetDouble(out double numero)
                    && double.IsFinite(numero)
                    && numero >= 1
                    && numero <= int.MaxValue)
                {
                    return (int)Math.Truncate(numero);
                }

                return null;
            default:
                if (reader.TokenType
                    is JsonTokenType.StartObject or JsonTokenType.StartArray)
                {
                    reader.TrySkip();
                }

                return null;
        }
    }

    public override void Write(
        Utf8JsonWriter writer,
        int? value,
        JsonSerializerOptions options)
    {
        if (value.HasValue)
        {
            writer.WriteNumberValue(value.Value);
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}
