using System.Text.Json;
using PER.Comandos.LineaComandos.Cola.Resultados;
using PER.Mensajeria.Core.Multimedia;

namespace PER.Mensajeria.Builder.Multimedia;

/// <summary>Los comandos que devuelven multimedia lo registran con .Resultado(new ProcesadorResultadoMultimediaComando()).</summary>
public sealed class ProcesadorResultadoMultimediaComando : IProcesadorResultadoComando
{
    public const string TipoResultado = "per.mensajeria.multimedia";

    public const int VersionResultado = 1;

    public const int EsquemaActual = 1;

    private const string ClaseTexto = "texto";
    private const string ClaseResultado = "resultado";
    private const string ClaseRespuesta = "respuesta";

    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public string Tipo => TipoResultado;

    public int Version => VersionResultado;

    public string Formato => "json";

    public Task<string?> SerializarAsync(object? salida, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(salida);

        string clase;
        object datos;

        switch (salida)
        {
            case string texto:
                clase = ClaseTexto;
                datos = texto;
                break;

            case ResultadoMultimediaComando resultado:
                resultado.Validar();
                clase = ClaseResultado;
                datos = resultado;
                break;

            case RespuestaMultimediaComando respuesta:
                respuesta.Validar();
                clase = ClaseRespuesta;
                datos = respuesta;
                break;

            default:
                throw new ArgumentException(
                    $"El tipo '{salida.GetType().FullName}' no se puede serializar como resultado multimedia.",
                    nameof(salida));
        }

        string contenido = JsonSerializer.Serialize(
            new SobreResultadoMultimedia
            {
                Clase = clase,
                Esquema = EsquemaActual,
                Datos = datos
            },
            Opciones);

        return Task.FromResult<string?>(contenido);
    }

    public Task<object?> DeserializarAsync(string? contenido, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(contenido))
        {
            throw new ArgumentException(
                "El contenido del sobre multimedia no puede estar vacío.",
                nameof(contenido));
        }

        SobreResultadoMultimedia sobre;
        try
        {
            sobre = JsonSerializer.Deserialize<SobreResultadoMultimedia>(contenido, Opciones)
                ?? throw new InvalidOperationException("El sobre multimedia no contiene datos.");
        }
        catch (JsonException excepcion)
        {
            throw new InvalidOperationException(
                "El contenido no es un sobre multimedia JSON válido.",
                excepcion);
        }

        if (sobre.Esquema != EsquemaActual)
        {
            throw new InvalidOperationException(
                $"El esquema {sobre.Esquema} del sobre multimedia no está admitido; se esperaba {EsquemaActual}.");
        }

        return sobre.Clase switch
        {
            ClaseTexto => Task.FromResult<object?>(LeerTexto(sobre.Datos)),
            ClaseResultado => Task.FromResult<object?>(LeerResultado(sobre.Datos)),
            ClaseRespuesta => Task.FromResult<object?>(LeerRespuesta(sobre.Datos)),
            _ => throw new InvalidOperationException(
                $"La clase '{sobre.Clase}' del sobre multimedia no está admitida.")
        };
    }

    private static string LeerTexto(object? datos)
    {
        if (datos is not JsonElement elemento
            || elemento.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException(
                "El sobre multimedia de clase 'texto' debe contener una cadena en 'datos'.");
        }

        return elemento.GetString() ?? string.Empty;
    }

    private static ResultadoMultimediaComando LeerResultado(object? datos)
    {
        ResultadoMultimediaComando resultado = (datos as JsonElement?)?.Deserialize<ResultadoMultimediaComando>(Opciones)
            ?? throw new InvalidOperationException(
                "El sobre multimedia de clase 'resultado' no contiene un resultado válido.");

        resultado.Validar();
        return resultado;
    }

    private static RespuestaMultimediaComando LeerRespuesta(object? datos)
    {
        RespuestaMultimediaComando respuesta = (datos as JsonElement?)?.Deserialize<RespuestaMultimediaComando>(Opciones)
            ?? throw new InvalidOperationException(
                "El sobre multimedia de clase 'respuesta' no contiene una respuesta válida.");

        respuesta.Validar();
        return respuesta;
    }

    private sealed class SobreResultadoMultimedia
    {
        public string Clase { get; set; } = string.Empty;

        public int Esquema { get; set; }

        public object? Datos { get; set; }
    }
}
