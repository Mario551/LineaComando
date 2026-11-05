using System.Globalization;
using System.Text;
using System.Text.Json;
using PER.Mensajeria.Core.Multimedia;

namespace PER.Mensajeria.Aplicacion.Contexto.Multimedia;

/// <summary>
/// Presentacion compacta del resultado multimedia de forma 1 para la IA. La IA no
/// necesita las referencias ni las URLs: solo el identificador de cada elemento y
/// los datos que le ayudan a elegir. Es el unico sitio donde se hace esta
/// transformacion, compartido por los adaptadores de IA.
/// </summary>
public static class PresentacionResultadoComandoMultimedia
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Si el contenido de una entrada <c>resultado_comando</c> es la forma 1,
    /// devuelve su presentacion compacta; en cualquier otro caso devuelve el
    /// contenido sin cambios.
    /// </summary>
    public static string Compactar(string? contenido)
    {
        if (string.IsNullOrWhiteSpace(contenido))
        {
            return contenido ?? string.Empty;
        }

        ResultadoMultimediaComando resultado;
        try
        {
            using JsonDocument documento = JsonDocument.Parse(contenido);
            JsonElement raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object
                || !TieneArregloElementos(raiz))
            {
                return contenido;
            }

            ResultadoMultimediaComando? leido =
                raiz.Deserialize<ResultadoMultimediaComando>(Opciones);
            if (leido is null)
            {
                return contenido;
            }

            resultado = leido;
            resultado.Validar();
        }
        catch (Exception excepcion) when (excepcion is JsonException or ArgumentException)
        {
            return contenido;
        }

        List<string> lineas = [];
        if (!string.IsNullOrWhiteSpace(resultado.Texto))
        {
            lineas.Add(resultado.Texto);
        }

        foreach (ElementoMultimedia elemento in resultado.Elementos)
        {
            lineas.Add(DescribirElemento(elemento));
        }

        if (resultado.VigenteHasta.HasValue)
        {
            lineas.Add(
                "Vigente hasta: "
                + resultado.VigenteHasta.Value.ToString("O", CultureInfo.InvariantCulture));
        }

        return lineas.Count == 0 ? contenido : string.Join('\n', lineas);
    }

    private static bool TieneArregloElementos(JsonElement raiz)
    {
        foreach (JsonProperty propiedad in raiz.EnumerateObject())
        {
            if (string.Equals(propiedad.Name, "elementos", StringComparison.OrdinalIgnoreCase)
                && propiedad.Value.ValueKind == JsonValueKind.Array)
            {
                return true;
            }
        }

        return false;
    }

    private static string DescribirElemento(ElementoMultimedia elemento)
    {
        StringBuilder linea = new();
        linea.Append('[').Append(elemento.Identificador).Append("] ");
        linea.Append(elemento.TipoContenido.TipoMensaje)
            .Append(" (")
            .Append(elemento.TipoContenido.Extension)
            .Append(')');

        if (!string.IsNullOrWhiteSpace(elemento.Descripcion))
        {
            linea.Append(" · ").Append(elemento.Descripcion);
        }

        if (!string.IsNullOrWhiteSpace(elemento.Pie))
        {
            linea.Append(" · Pie: «").Append(elemento.Pie).Append('»');
        }

        return linea.ToString();
    }
}
