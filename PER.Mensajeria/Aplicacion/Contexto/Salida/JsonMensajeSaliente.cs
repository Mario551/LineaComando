using System.Text.Json;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

/// <summary>
/// Lecturas tolerantes de las propiedades de un elemento de <c>mensajes[]</c>.
/// </summary>
internal static class JsonMensajeSaliente
{
    public static string? LeerTexto(JsonElement elemento, string propiedad)
    {
        if (elemento.ValueKind != JsonValueKind.Object
            || !elemento.TryGetProperty(propiedad, out JsonElement valor)
            || valor.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return valor.GetString();
    }

    public static bool TryLeerNumero(
        JsonElement elemento,
        string propiedad,
        out double numero)
    {
        numero = 0;
        if (elemento.ValueKind != JsonValueKind.Object
            || !elemento.TryGetProperty(propiedad, out JsonElement valor)
            || valor.ValueKind != JsonValueKind.Number)
        {
            return false;
        }

        return valor.TryGetDouble(out numero);
    }

    public static bool TryLeerArreglo(
        JsonElement elemento,
        string propiedad,
        out JsonElement arreglo)
    {
        arreglo = default;
        if (elemento.ValueKind != JsonValueKind.Object
            || !elemento.TryGetProperty(propiedad, out JsonElement valor)
            || valor.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        arreglo = valor;
        return true;
    }

    public static string? LeerTextoDeObjeto(
        JsonElement objeto,
        string propiedad,
        StringComparison comparacion)
    {
        if (objeto.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (JsonProperty propiedadJson in objeto.EnumerateObject())
        {
            if (string.Equals(propiedadJson.Name, propiedad, comparacion)
                && propiedadJson.Value.ValueKind == JsonValueKind.String)
            {
                return propiedadJson.Value.GetString();
            }
        }

        return null;
    }

    public static bool TryLeerNumeroDeObjeto(
        JsonElement objeto,
        string propiedad,
        StringComparison comparacion,
        out double numero)
    {
        numero = 0;
        if (objeto.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (JsonProperty propiedadJson in objeto.EnumerateObject())
        {
            if (string.Equals(propiedadJson.Name, propiedad, comparacion)
                && propiedadJson.Value.ValueKind == JsonValueKind.Number)
            {
                return propiedadJson.Value.TryGetDouble(out numero);
            }
        }

        return false;
    }
}
