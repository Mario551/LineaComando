using System.Text.Json;
using PER.Comandos.LineaComandos.Cola.Resultados;
using PER.Mensajeria.Core.Multimedia;

namespace PER.Mensajeria.Builder.Multimedia;

/// <summary>
/// Procesador de resultados de los comandos que devuelven multimedia. El comando
/// registra el procesador y devuelve una de las dos formas del contrato:
/// <code>
/// return ResultadoComando.Exito(new ResultadoMultimediaComando { … });
/// // al registrar el comando
/// .Resultado(new ProcesadorResultadoMultimediaComando())
/// </code>
/// La salida se guarda en un sobre JSON con la clase (<c>texto</c>, <c>resultado</c>
/// o <c>respuesta</c>) y el esquema. La versión del procesador es fija; la evolución
/// del contrato se expresa en <c>esquema</c>.
/// </summary>
public sealed class ProcesadorResultadoMultimediaComando : IProcesadorResultadoComando
{
    /// <summary>Tipo con el que se registra el procesador en LineaComando.</summary>
    public const string TipoResultado = "per.mensajeria.multimedia";

    /// <summary>Versión fija del procesador.</summary>
    public const int VersionResultado = 1;

    /// <summary>Versión del sobre que entiende esta implementación.</summary>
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

    /// <summary>
    /// Serializa un texto, un <see cref="ResultadoMultimediaComando"/> o una
    /// <see cref="RespuestaMultimediaComando"/> dentro del sobre multimedia.
    /// </summary>
    /// <exception cref="ArgumentNullException">La salida es nula.</exception>
    /// <exception cref="ArgumentException">La salida no es de un tipo admitido.</exception>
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

    /// <summary>
    /// Deserializa el sobre y devuelve el tipo original: <see cref="string"/>,
    /// <see cref="ResultadoMultimediaComando"/> o <see cref="RespuestaMultimediaComando"/>.
    /// </summary>
    /// <exception cref="ArgumentException">El contenido está vacío.</exception>
    /// <exception cref="InvalidOperationException">El sobre no es válido o su clase/esquema no se admite.</exception>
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
