using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Entidad.DTO.IntencionOpenRouter;

namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;

public class OpenRouterCliente : IOpenRouterCliente
{
    private const string RutaChat = "chat/completions";
    private const string MarcadorBytesOmitidos = " bytes omitidos";

    private static readonly Regex PatronDataUrl = new(
        "data:(?<mime>[^;\"]+);base64,(?<datos>[A-Za-z0-9+/=]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex PatronAudioBase64 = new(
        "\"data\":\"(?<datos>[A-Za-z0-9+/=]{128,})\"",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly HttpClient httpClient;
    private readonly ILogger<OpenRouterCliente> logger;

    public OpenRouterCliente(
        HttpClient httpClient,
        ILogger<OpenRouterCliente> logger)
    {
        this.httpClient = httpClient;
        this.logger = logger;
    }

    public async Task<ResultadoOpenRouterCliente> CompletarChatAsync(
        DTOOpenRouterSolicitudChat solicitud,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        string solicitudJson = JsonSerializer.Serialize(solicitud, OpenRouterSerializacion.Opciones);
        // La informacion tecnica no debe guardar el base64 completo de los medios.
        string solicitudJsonRegistro = SanitizarBase64(solicitudJson);
        using HttpRequestMessage peticion = new(HttpMethod.Post, RutaChat)
        {
            Content = new StringContent(solicitudJson, Encoding.UTF8, "application/json")
        };
        peticion.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using HttpResponseMessage respuestaHttp = await httpClient.SendAsync(peticion, cancellationToken);
            string respuestaJson = await respuestaHttp.Content.ReadAsStringAsync(cancellationToken);
            DTOOpenRouterRespuestaChat? respuesta;
            try
            {
                respuesta = DeserializarRespuesta(respuestaJson);
            }
            catch (JsonException excepcion)
            {
                logger.LogError(
                    excepcion,
                    "OpenRouter devolvio JSON invalido. StatusCode={StatusCode}",
                    (int)respuestaHttp.StatusCode);
                return ResultadoOpenRouterCliente.Fallo(
                    respuestaHttp.StatusCode,
                    solicitudJsonRegistro,
                    respuestaJson,
                    "OpenRouter devolvio JSON invalido.",
                    "invalid_json");
            }

            DTOOpenRouterError? errorOpenRouter = ObtenerError(respuesta);

            if (respuestaHttp.IsSuccessStatusCode
                && respuesta is not null
                && errorOpenRouter is null)
            {
                logger.LogInformation(
                    "OpenRouter respondio correctamente. StatusCode={StatusCode}, Modelo={Modelo}, Proveedor={Proveedor}",
                    (int)respuestaHttp.StatusCode,
                    respuesta.Modelo,
                    respuesta.Proveedor);

                return ResultadoOpenRouterCliente.Exito(
                    respuestaHttp.StatusCode,
                    respuesta,
                    solicitudJsonRegistro,
                    respuestaJson);
            }

            string? tipoError = ObtenerTipoError(errorOpenRouter);
            string mensaje = errorOpenRouter?.Mensaje
                ?? (respuestaHttp.IsSuccessStatusCode
                    ? "OpenRouter devolvio una respuesta vacia o con error."
                    : $"OpenRouter devolvio HTTP {(int)respuestaHttp.StatusCode}.");

            logger.LogError(
                "OpenRouter devolvio error. StatusCode={StatusCode}, TipoError={TipoError}, Mensaje={Mensaje}",
                (int)respuestaHttp.StatusCode,
                tipoError,
                mensaje);

            return ResultadoOpenRouterCliente.Fallo(
                respuestaHttp.StatusCode,
                solicitudJsonRegistro,
                respuestaJson,
                mensaje,
                tipoError,
                errorOpenRouter);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException excepcion)
        {
            logger.LogError(excepcion, "La solicitud a OpenRouter supero el timeout configurado.");
            return ResultadoOpenRouterCliente.Fallo(
                null,
                solicitudJsonRegistro,
                string.Empty,
                "La solicitud a OpenRouter supero el timeout configurado.",
                "timeout");
        }
        catch (HttpRequestException excepcion)
        {
            logger.LogError(excepcion, "Fallo la comunicacion HTTP con OpenRouter.");
            return ResultadoOpenRouterCliente.Fallo(
                excepcion.StatusCode,
                solicitudJsonRegistro,
                string.Empty,
                excepcion.Message,
                "http_request_error");
        }
    }

    private static DTOOpenRouterRespuestaChat? DeserializarRespuesta(string respuestaJson)
    {
        if (string.IsNullOrWhiteSpace(respuestaJson))
        {
            return null;
        }

        return JsonSerializer.Deserialize<DTOOpenRouterRespuestaChat>(
            respuestaJson,
            OpenRouterSerializacion.Opciones);
    }

    private static string SanitizarBase64(string solicitudJson)
    {
        if (!solicitudJson.Contains(";base64,", StringComparison.Ordinal)
            && !solicitudJson.Contains("\"data\":\"", StringComparison.Ordinal))
        {
            return solicitudJson;
        }

        string sinDataUrl = PatronDataUrl.Replace(
            solicitudJson,
            coincidencia => string.Concat(
                "data:",
                coincidencia.Groups["mime"].Value,
                ";base64,",
                CalcularBytesBase64(coincidencia.Groups["datos"].Value).ToString(System.Globalization.CultureInfo.InvariantCulture),
                MarcadorBytesOmitidos));

        return PatronAudioBase64.Replace(
            sinDataUrl,
            coincidencia => string.Concat(
                "\"data\":\"",
                CalcularBytesBase64(coincidencia.Groups["datos"].Value).ToString(System.Globalization.CultureInfo.InvariantCulture),
                MarcadorBytesOmitidos,
                "\""));
    }

    private static long CalcularBytesBase64(string datos)
    {
        int relleno = datos.EndsWith("==", StringComparison.Ordinal)
            ? 2
            : datos.EndsWith('=')
                ? 1
                : 0;
        return (datos.Length / 4L * 3L) - relleno;
    }

    private static string? ObtenerTipoError(DTOOpenRouterError? error)
    {
        if (error is null)
        {
            return null;
        }

        if (error.Metadata is JsonElement metadata
            && metadata.ValueKind == JsonValueKind.Object
            && metadata.TryGetProperty("error_type", out JsonElement tipoError)
            && tipoError.ValueKind == JsonValueKind.String)
        {
            string? valorTipoError = tipoError.GetString();
            if (!string.IsNullOrWhiteSpace(valorTipoError))
            {
                return valorTipoError;
            }
        }

        if (error.Codigo is JsonElement codigo
            && codigo.ValueKind == JsonValueKind.String)
        {
            string? valorCodigo = codigo.GetString();
            if (!string.IsNullOrWhiteSpace(valorCodigo))
            {
                return valorCodigo;
            }
        }

        return null;
    }

    private static DTOOpenRouterError? ObtenerError(DTOOpenRouterRespuestaChat? respuesta)
    {
        return respuesta?.Error
            ?? respuesta?.Elecciones
                .Select(eleccion => eleccion.Error)
                .FirstOrDefault(error => error is not null);
    }
}
