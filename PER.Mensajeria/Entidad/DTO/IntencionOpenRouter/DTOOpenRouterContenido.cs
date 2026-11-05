namespace PER.Mensajeria.Entidad.DTO.IntencionOpenRouter;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Contenido de un mensaje OpenRouter: texto plano o lista de partes. Mantiene
/// la serializacion de texto sin cambios (se escribe como string) y permite
/// adjuntar imagenes, audio y video como partes.
/// </summary>
[JsonConverter(typeof(DTOOpenRouterContenidoConvertidor))]
public sealed class DTOOpenRouterContenido
{
    public string? Texto { get; init; }

    public List<DTOOpenRouterParteContenido>? Partes { get; init; }

    public static DTOOpenRouterContenido DesdeTexto(string texto)
    {
        return new DTOOpenRouterContenido { Texto = texto };
    }

    public static DTOOpenRouterContenido DesdePartes(
        IEnumerable<DTOOpenRouterParteContenido> partes)
    {
        return new DTOOpenRouterContenido { Partes = partes.ToList() };
    }

    public static implicit operator DTOOpenRouterContenido?(string? texto)
    {
        return texto is null ? null : DesdeTexto(texto);
    }

    public static implicit operator string?(DTOOpenRouterContenido? contenido)
    {
        return contenido?.Texto;
    }
}

public sealed class DTOOpenRouterContenidoConvertidor
    : JsonConverter<DTOOpenRouterContenido>
{
    public override DTOOpenRouterContenido? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            return DTOOpenRouterContenido.DesdeTexto(
                reader.GetString() ?? string.Empty);
        }

        if (reader.TokenType == JsonTokenType.StartArray)
        {
            List<DTOOpenRouterParteContenido>? partes =
                JsonSerializer.Deserialize<List<DTOOpenRouterParteContenido>>(
                    ref reader,
                    options);
            return partes is null
                ? null
                : DTOOpenRouterContenido.DesdePartes(partes);
        }

        throw new JsonException(
            "El contenido de un mensaje OpenRouter debe ser texto o una lista de partes.");
    }

    public override void Write(
        Utf8JsonWriter writer,
        DTOOpenRouterContenido value,
        JsonSerializerOptions options)
    {
        if (value.Partes is not null)
        {
            JsonSerializer.Serialize(writer, value.Partes, options);
            return;
        }

        if (value.Texto is not null)
        {
            writer.WriteStringValue(value.Texto);
            return;
        }

        writer.WriteNullValue();
    }
}
