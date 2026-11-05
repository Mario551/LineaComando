using System.Text.Json;
using System.Text.Json.Serialization;

namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Serializa <see cref="TipoContenidoMultimedia"/> como su MIME para que el tipo
/// cerrado se pueda persistir y transportar sin perder información.
/// </summary>
public sealed class TipoContenidoMultimediaJsonConverter : JsonConverter<TipoContenidoMultimedia>
{
    public override TipoContenidoMultimedia Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException(
                "El tipo de contenido multimedia debe serializarse como su MIME en una cadena.");
        }

        string? mime = reader.GetString();
        try
        {
            return TipoContenidoMultimedia.DesdeMime(mime ?? string.Empty);
        }
        catch (ArgumentException excepcion)
        {
            throw new JsonException(excepcion.Message, excepcion);
        }
    }

    public override void Write(
        Utf8JsonWriter writer,
        TipoContenidoMultimedia value,
        JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.Mime);
    }
}
