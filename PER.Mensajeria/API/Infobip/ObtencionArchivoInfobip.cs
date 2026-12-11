using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using PER.Mensajeria.API.Canal;

namespace PER.Mensajeria.API.Infobip;

public class ObtencionArchivoInfobip : IObtencionArchivoCanal
{
    public const string NombreProveedor = "infobip";

    private const int TamanoBufferBytes = 81920;
    private const int MaximoRedirecciones = 5;

    private static readonly Regex PatronRutaMediaWhatsApp = new(
        @"^/whatsapp/[0-9]+/senders/[^/]+/media/[^/]+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly HttpClient httpClient;
    private readonly ConfiguracionClienteInfobip configuracion;
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> resolverDns;

    public ObtencionArchivoInfobip(
        HttpClient httpClient,
        ConfiguracionClienteInfobip configuracion,
        Func<string, CancellationToken, Task<IPAddress[]>>? resolverDns = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();

        this.httpClient = httpClient;
        this.configuracion = configuracion;
        this.resolverDns = resolverDns ?? Dns.GetHostAddressesAsync;
        this.httpClient.Timeout = configuracion.Timeout;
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

        ValidarRutaMediaWhatsApp(ubicacion, uri);

        Uri uriActual = uri;
        bool enviarAutorizacion = true;

        for (int salto = 0; ; salto++)
        {
            using HttpRequestMessage peticion = new(HttpMethod.Get, uriActual);
            if (enviarAutorizacion)
            {
                peticion.Headers.Authorization =
                    new AuthenticationHeaderValue("App", configuracion.ApiKey);
            }

            using HttpResponseMessage respuesta = await httpClient.SendAsync(
                peticion,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (EsRedireccion(respuesta.StatusCode))
            {
                if (salto >= MaximoRedirecciones)
                {
                    throw new InvalidOperationException(
                        "Se supero el limite de redirecciones al descargar el archivo de Infobip.");
                }

                Uri? location = respuesta.Headers.Location;
                respuesta.Dispose();

                uriActual = await ValidarYResolverRedireccionAsync(
                    uriActual,
                    location,
                    cancellationToken);
                enviarAutorizacion = false; // Nunca reenviar la ApiKey al CDN
                continue;
            }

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
    }

    private static void ValidarRutaMediaWhatsApp(string ubicacion, Uri uri)
    {
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new InvalidOperationException(
                "La ubicacion del archivo de Infobip no debe incluir credenciales.");
        }

        if (ContieneRutaSospechosa(ubicacion) || ContieneRutaSospechosa(uri.AbsolutePath))
        {
            throw new InvalidOperationException(
                "La ubicacion del archivo de Infobip contiene una ruta no permitida.");
        }

        if (!PatronRutaMediaWhatsApp.IsMatch(uri.AbsolutePath))
        {
            throw new InvalidOperationException(
                "La ubicacion del archivo de Infobip no corresponde a un endpoint de medios de WhatsApp.");
        }

        foreach (string segmento in uri.AbsolutePath.Split(
                     '/',
                     StringSplitOptions.RemoveEmptyEntries))
        {
            if (segmento is "." or "..")
            {
                throw new InvalidOperationException(
                    "La ubicacion del archivo de Infobip contiene segmentos de ruta no permitidos.");
            }
        }
    }

    private static bool ContieneRutaSospechosa(string valor)
    {
        // Uri normaliza "..", "%2e%2e" y "\" antes de exponer AbsolutePath, por lo que
        // tambien se inspecciona la ubicacion original sin normalizar.
        return valor.Contains("..", StringComparison.Ordinal)
            || valor.Contains("%2e", StringComparison.OrdinalIgnoreCase)
            || valor.Contains("%2f", StringComparison.OrdinalIgnoreCase)
            || valor.Contains("%5c", StringComparison.OrdinalIgnoreCase)
            || valor.Contains("%25", StringComparison.OrdinalIgnoreCase)
            || valor.Contains('\\');
    }

    private static bool EsRedireccion(HttpStatusCode estado)
    {
        return estado is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Found
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;
    }

    private async Task<Uri> ValidarYResolverRedireccionAsync(
        Uri uriActual,
        Uri? location,
        CancellationToken cancellationToken)
    {
        if (location is null)
        {
            throw new InvalidOperationException(
                "La redireccion de Infobip no incluye cabecera Location.");
        }

        Uri destino = location.IsAbsoluteUri ? location : new Uri(uriActual, location);

        if (!destino.IsAbsoluteUri
            || !string.Equals(destino.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "La redireccion de Infobip debe apuntar a una URL https.");
        }

        string host = destino.DnsSafeHost.TrimEnd('.');
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException(
                "La redireccion de Infobip no incluye un host valido.");
        }

        if (EsHostnameInterno(host))
        {
            throw new InvalidOperationException(
                $"La redireccion de Infobip apunta a un host interno '{host}'.");
        }

        if (IPAddress.TryParse(host, out IPAddress? ipLiteral))
        {
            if (!EsIpPublica(ipLiteral))
            {
                throw new InvalidOperationException(
                    $"La redireccion de Infobip apunta a una IP no publica '{host}'.");
            }

            return destino;
        }

        IPAddress[] direcciones = await resolverDns(destino.DnsSafeHost, cancellationToken);

        if (direcciones is null || direcciones.Length == 0)
        {
            throw new InvalidOperationException(
                $"La redireccion de Infobip apunta a un host sin direcciones IP '{host}'.");
        }

        foreach (IPAddress direccion in direcciones)
        {
            if (!EsIpPublica(direccion))
            {
                throw new InvalidOperationException(
                    $"La redireccion de Infobip resuelve a una IP no publica '{direccion}'.");
            }
        }

        return destino;
    }

    public static bool EsHostnameInterno(string host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host = host.Trim().TrimEnd('.');

        return string.IsNullOrEmpty(host)
            || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase);
    }

    public static bool EsIpPublica(IPAddress direccion)
    {
        ArgumentNullException.ThrowIfNull(direccion);

        if (direccion.IsIPv4MappedToIPv6)
        {
            direccion = direccion.MapToIPv4();
        }

        return direccion.AddressFamily switch
        {
            AddressFamily.InterNetwork => EsIpv4Publica(direccion),
            AddressFamily.InterNetworkV6 => EsIpv6Publica(direccion),
            _ => false
        };
    }

    private static bool EsIpv4Publica(IPAddress direccion)
    {
        if (IPAddress.IsLoopback(direccion))
        {
            return false;
        }

        byte[] b = direccion.GetAddressBytes();

        return !(
            b[0] == 0                                             // 0.0.0.0/8 (no especificadas)
            || b[0] == 10                                         // 10.0.0.0/8 (RFC1918)
            || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)         // 100.64.0.0/10 (CGNAT)
            || b[0] == 127                                        // 127.0.0.0/8 (loopback)
            || (b[0] == 169 && b[1] == 254)                       // 169.254.0.0/16 (link-local)
            || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)          // 172.16.0.0/12 (RFC1918)
            || (b[0] == 192 && b[1] == 0 && b[2] == 0)            // 192.0.0.0/24 (IETF)
            || (b[0] == 192 && b[1] == 0 && b[2] == 2)            // 192.0.2.0/24 (documentacion)
            || (b[0] == 192 && b[1] == 88 && b[2] == 99)          // 192.88.99.0/24 (6to4 relay)
            || (b[0] == 192 && b[1] == 168)                       // 192.168.0.0/16 (RFC1918)
            || (b[0] == 198 && (b[1] == 18 || b[1] == 19))        // 198.18.0.0/15 (benchmarking)
            || (b[0] == 198 && b[1] == 51 && b[2] == 100)         // 198.51.100.0/24 (documentacion)
            || (b[0] == 203 && b[1] == 0 && b[2] == 113)          // 203.0.113.0/24 (documentacion)
            || b[0] >= 224);                                      // 224.0.0.0/4 y 240.0.0.0/4
    }

    private static bool EsIpv6Publica(IPAddress direccion)
    {
        if (IPAddress.IsLoopback(direccion)
            || direccion.Equals(IPAddress.IPv6Any)   // :: (no especificada)
            || direccion.IsIPv6LinkLocal             // fe80::/10
            || direccion.IsIPv6SiteLocal             // fec0::/10
            || direccion.IsIPv6Multicast             // ff00::/8
            || direccion.IsIPv6Teredo)               // 2001::/32
        {
            return false;
        }

        byte[] b = direccion.GetAddressBytes();

        // Allowlist estricta: solo se admite Global Unicast 2000::/3.
        if ((b[0] & 0xE0) != 0x20)
        {
            return false;
        }

        bool esTeredo = b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x00 && b[3] == 0x00;
        bool esBenchmarking = b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x00 && b[3] == 0x02
            && b[4] == 0x00 && b[5] == 0x00;
        bool esOrchid = b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x00
            && ((b[3] & 0xF0) == 0x10 || (b[3] & 0xF0) == 0x20);
        bool esDocumentacion = b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0D && b[3] == 0xB8;
        bool esSeisACuatro = b[0] == 0x20 && b[1] == 0x02;

        return !(esTeredo || esBenchmarking || esOrchid || esDocumentacion || esSeisACuatro);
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
