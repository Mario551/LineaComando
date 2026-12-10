using System.Net;
using System.Net.Http.Headers;
using PER.Mensajeria.API.Canal;

namespace PER.Mensajeria.API.Infobip;

public class ObtencionArchivoInfobip : IObtencionArchivoCanal
{
    public const string NombreProveedor = "infobip";

    private const int TamanoBufferBytes = 81920;

    private readonly HttpClient httpClient;
    private readonly ConfiguracionClienteInfobip configuracion;

    public ObtencionArchivoInfobip(
        HttpClient httpClient,
        ConfiguracionClienteInfobip configuracion)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();

        this.httpClient = httpClient;
        this.configuracion = configuracion;
        this.httpClient.Timeout = configuracion.Timeout;
    }

    public ObtencionArchivoInfobip(
        HttpClient httpClient,
        ConfiguracionClienteInfobip configuracion,
        Func<string, CancellationToken, Task<IPAddress[]>>? resolverDns)
        : this(httpClient, configuracion)
    {
    }

    public string Proveedor => NombreProveedor;

    public async Task<ContenidoArchivoCanal> DescargarAsync(
        string ubicacion,
        long tamanoMaximoBytes,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ubicacion);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tamanoMaximoBytes);

        if (!Uri.TryCreate(ubicacion, UriKind.Absolute, out Uri? uri))
        {
            throw new InvalidOperationException(
                "La ubicacion del archivo de Infobip no es una URL absoluta valida.");
        }

        // La clave solo viaja al host, esquema y puerto configurados (por http:// iría sin cifrar).
        if (!string.Equals(
                uri.Host,
                configuracion.Servidor.Host,
                StringComparison.OrdinalIgnoreCase)
            || !string.Equals(uri.Scheme, configuracion.Servidor.Scheme, StringComparison.OrdinalIgnoreCase)
            || uri.Port != configuracion.Servidor.Port)
        {
            throw new InvalidOperationException(
                $"El host '{uri.Host}' no esta permitido para descargar archivos de Infobip.");
        }

        using HttpRequestMessage peticion = new(HttpMethod.Get, uri);
        peticion.Headers.Authorization =
            new AuthenticationHeaderValue("App", configuracion.ApiKey);

        using HttpResponseMessage respuesta = await httpClient.SendAsync(
            peticion,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (!respuesta.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Infobip devolvio HTTP {(int)respuesta.StatusCode} al descargar el archivo.",
                null,
                respuesta.StatusCode);
        }

        if (respuesta.Content.Headers.ContentLength is long longitud
            && longitud > tamanoMaximoBytes)
        {
            throw new InvalidOperationException(
                $"El archivo de Infobip supera el tamano maximo permitido de {tamanoMaximoBytes} bytes.");
        }

        byte[] contenido = await LeerContenidoAsync(
            respuesta.Content,
            tamanoMaximoBytes,
            cancellationToken);

        return new ContenidoArchivoCanal
        {
            Contenido = contenido,
            TipoContenido = respuesta.Content.Headers.ContentType?.MediaType
        };
    }

    private static async Task<byte[]> LeerContenidoAsync(
        HttpContent contenido,
        long tamanoMaximoBytes,
        CancellationToken cancellationToken)
    {
        await using Stream flujo = await contenido.ReadAsStreamAsync(cancellationToken);
        using MemoryStream memoria = new();
        byte[] buffer = new byte[TamanoBufferBytes];
        long total = 0;

        while (true)
        {
            int leidos = await flujo.ReadAsync(buffer, cancellationToken);
            if (leidos == 0)
            {
                break;
            }

            total += leidos;
            if (total > tamanoMaximoBytes)
            {
                throw new InvalidOperationException(
                    $"El archivo de Infobip supera el tamano maximo permitido de {tamanoMaximoBytes} bytes.");
            }

            memoria.Write(buffer, 0, leidos);
        }

        return memoria.ToArray();
    }
}
