using System.Net;
using System.Net.Http.Headers;
using PER.Mensajeria.API.Canal;
using PER.Mensajeria.API.Infobip;

namespace APITest;

public class ObtencionArchivoInfobipTest
{
    private const string ServidorInfobip = "https://prueba.api.infobip.com";
    private const string ApiKey = "api-key-prueba";

    [Fact]
    public async Task ObtencionInfobip_DebeEnviarClaveSoloAlHostDeInfobip()
    {
        int llamadas = 0;
        AuthenticationHeaderValue? autorizacion = null;
        HttpMethod? metodo = null;
        HttpMessageHandler handler = new HandlerPrueba((request, _) =>
        {
            llamadas++;
            autorizacion = request.Headers.Authorization;
            metodo = request.Method;
            ByteArrayContent contenido = new([1, 2, 3]);
            contenido.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = contenido
            });
        });
        ObtencionArchivoInfobip obtencion = CrearObtencion(handler);

        ContenidoArchivoCanal resultado = await obtencion.DescargarAsync(
            $"{ServidorInfobip}/whatsapp/1/senders/34600/media/abc123",
            tamanoMaximoBytes: 1024,
            CancellationToken.None);

        Assert.Equal([1, 2, 3], resultado.Contenido);
        Assert.Equal(3, resultado.TamanoBytes);
        Assert.Equal("image/png", resultado.TipoContenido);
        Assert.Equal("App", autorizacion?.Scheme);
        Assert.Equal(ApiKey, autorizacion?.Parameter);
        Assert.Equal(HttpMethod.Get, metodo);
        Assert.Equal(1, llamadas);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            obtencion.DescargarAsync(
                "https://otro.example.com/media/abc123",
                tamanoMaximoBytes: 1024,
                CancellationToken.None));

        Assert.Equal(1, llamadas);
    }

    [Fact]
    public async Task ObtencionInfobip_TamanoExcedido_DebeFallar()
    {
        HttpMessageHandler handler = new HandlerPrueba((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(new byte[10])
            }));
        ObtencionArchivoInfobip obtencion = CrearObtencion(handler);

        InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(
            () => obtencion.DescargarAsync(
                $"{ServidorInfobip}/whatsapp/1/senders/34600/media/abc123",
                tamanoMaximoBytes: 5,
                CancellationToken.None));

        Assert.Contains("tamano maximo", excepcion.Message);
    }

    [Fact]
    public async Task ObtencionInfobip_TamanoExcedidoSinContentLength_DebeCortarLaLectura()
    {
        HttpMessageHandler handler = new HandlerPrueba((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ContenidoSinLongitud(new byte[10])
            }));
        ObtencionArchivoInfobip obtencion = CrearObtencion(handler);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            obtencion.DescargarAsync(
                $"{ServidorInfobip}/whatsapp/1/senders/34600/media/abc123",
                tamanoMaximoBytes: 5,
                CancellationToken.None));
    }

    [Theory]
    [InlineData("/account/1/balance?.txt")]
    [InlineData("/media/abc123")]
    [InlineData("/whatsapp/1/senders/34600/media/../../account/1/balance")]
    [InlineData("/whatsapp/1/senders/34600/media/%2e%2e/%2e%2e/account/1/balance")]
    [InlineData("/whatsapp/1/senders/34600/media/..\\..\\account")]
    public async Task ObtencionInfobip_RutaFueraDeMediaWhatsApp_DebeFallarSinLlamarHttp(string ruta)
    {
        int llamadas = 0;
        HttpMessageHandler handler = new HandlerPrueba((_, _) =>
        {
            llamadas++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3])
            });
        });
        ObtencionArchivoInfobip obtencion = CrearObtencion(handler);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            obtencion.DescargarAsync(
                $"{ServidorInfobip}{ruta}",
                tamanoMaximoBytes: 1024,
                CancellationToken.None));

        Assert.Equal(0, llamadas);
    }

    [Fact]
    public async Task ObtencionInfobip_Redireccion302ACdnHttpsPublico_DebeDescargarSinAuthorization()
    {
        int llamadas = 0;
        AuthenticationHeaderValue? autorizacionPrimera = null;
        AuthenticationHeaderValue? autorizacionSegunda = null;
        Uri? uriSegunda = null;
        HttpMessageHandler handler = new HandlerPrueba((request, _) =>
        {
            llamadas++;
            if (llamadas == 1)
            {
                autorizacionPrimera = request.Headers.Authorization;
                HttpResponseMessage redireccion = new(HttpStatusCode.Found);
                redireccion.Headers.Location = new Uri("https://cdn.infobip.test/archivo");
                return Task.FromResult(redireccion);
            }

            autorizacionSegunda = request.Headers.Authorization;
            uriSegunda = request.RequestUri;
            ByteArrayContent contenido = new([7, 8, 9]);
            contenido.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = contenido
            });
        });
        ObtencionArchivoInfobip obtencion = CrearObtencion(
            handler,
            (_, _) => Task.FromResult(new[] { IPAddress.Parse("93.184.216.34") }));

        ContenidoArchivoCanal resultado = await obtencion.DescargarAsync(
            $"{ServidorInfobip}/whatsapp/1/senders/34600/media/abc123",
            tamanoMaximoBytes: 1024,
            CancellationToken.None);

        Assert.Equal([7, 8, 9], resultado.Contenido);
        Assert.Equal("image/jpeg", resultado.TipoContenido);
        Assert.Equal(2, llamadas);
        Assert.Equal("App", autorizacionPrimera?.Scheme);
        Assert.Equal(ApiKey, autorizacionPrimera?.Parameter);
        Assert.Equal(new Uri("https://cdn.infobip.test/archivo"), uriSegunda);
        Assert.Null(autorizacionSegunda);
    }

    [Theory]
    [InlineData("http://cdn.infobip.test/archivo", "93.184.216.34")]
    [InlineData("https://127.0.0.1/interno", null)]
    [InlineData("https://169.254.169.254/latest/meta-data", null)]
    [InlineData("https://localhost/admin", null)]
    [InlineData("https://interno.ejemplo.test/archivo", "10.0.0.5")]
    [InlineData("https://[::ffff:127.0.0.1]/interno", null)]
    public async Task ObtencionInfobip_Redireccion302Insegura_DebeFallarSinSeguir(
        string ubicacionRedirect,
        string? ipResuelta)
    {
        int llamadas = 0;
        HttpMessageHandler handler = new HandlerPrueba((_, _) =>
        {
            llamadas++;
            if (llamadas == 1)
            {
                HttpResponseMessage redireccion = new(HttpStatusCode.Found);
                redireccion.Headers.Location = new Uri(ubicacionRedirect);
                return Task.FromResult(redireccion);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3])
            });
        });
        Func<string, CancellationToken, Task<IPAddress[]>> resolverDns = ipResuelta is not null
            ? (_, _) => Task.FromResult(new[] { IPAddress.Parse(ipResuelta) })
            : (_, _) => Task.FromResult(new[] { IPAddress.Parse("93.184.216.34") });
        ObtencionArchivoInfobip obtencion = CrearObtencion(handler, resolverDns);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            obtencion.DescargarAsync(
                $"{ServidorInfobip}/whatsapp/1/senders/34600/media/abc123",
                tamanoMaximoBytes: 1024,
                CancellationToken.None));

        Assert.Equal(1, llamadas);
    }

    [Fact]
    public async Task ObtencionInfobip_ExcesoDeRedirecciones302_DebeFallar()
    {
        int llamadasExceso = 0;
        HttpMessageHandler handlerExceso = new HandlerPrueba((_, _) =>
        {
            llamadasExceso++;
            HttpResponseMessage redireccion = new(HttpStatusCode.Found);
            redireccion.Headers.Location = new Uri($"https://cdn.infobip.test/salto-{llamadasExceso}");
            return Task.FromResult(redireccion);
        });
        ObtencionArchivoInfobip obtencionExceso = CrearObtencion(
            handlerExceso,
            (_, _) => Task.FromResult(new[] { IPAddress.Parse("93.184.216.34") }));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            obtencionExceso.DescargarAsync(
                $"{ServidorInfobip}/whatsapp/1/senders/34600/media/abc123",
                tamanoMaximoBytes: 1024,
                CancellationToken.None));

        Assert.Equal(6, llamadasExceso);

        int llamadasSinLocation = 0;
        HttpMessageHandler handlerSinLocation = new HandlerPrueba((_, _) =>
        {
            llamadasSinLocation++;
            HttpResponseMessage redireccion = new(HttpStatusCode.Found);
            redireccion.Headers.Location = null;
            return Task.FromResult(redireccion);
        });
        ObtencionArchivoInfobip obtencionSinLocation = CrearObtencion(
            handlerSinLocation,
            (_, _) => Task.FromResult(new[] { IPAddress.Parse("93.184.216.34") }));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            obtencionSinLocation.DescargarAsync(
                $"{ServidorInfobip}/whatsapp/1/senders/34600/media/abc123",
                tamanoMaximoBytes: 1024,
                CancellationToken.None));

        Assert.Equal(1, llamadasSinLocation);
    }

    [Theory]
    [InlineData("https://prueba.api.infobip.com/whatsapp/1/senders/34600/media/%252e%252e%252f%252e%252e%252faccount")]
    [InlineData("https://prueba.api.infobip.com/whatsapp/1/senders/34600%2fextra/media/abc123")]
    [InlineData("https://prueba.api.infobip.com/whatsapp/1/senders/34600/media/abc%5cdef")]
    [InlineData("https://usuario:clave@prueba.api.infobip.com/whatsapp/1/senders/34600/media/abc123")]
    public async Task ObtencionInfobip_RutaConEncodingPeligrosoOUserInfo_DebeFallarSinLlamarHttp(string ubicacion)
    {
        int llamadas = 0;
        HttpMessageHandler handler = new HandlerPrueba((_, _) =>
        {
            llamadas++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3])
            });
        });
        ObtencionArchivoInfobip obtencion = CrearObtencion(handler);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            obtencion.DescargarAsync(
                ubicacion,
                tamanoMaximoBytes: 1024,
                CancellationToken.None));

        Assert.Equal(0, llamadas);
    }

    [Theory]
    [InlineData("https://[::127.0.0.1]/admin")]
    [InlineData("https://[::ffff:0:127.0.0.1]/admin")]
    [InlineData("https://[2002:7f00:1::1]/admin")]
    [InlineData("https://[64:ff9b:1::7f00:1]/admin")]
    [InlineData("https://198.18.0.1/admin")]
    [InlineData("https://sub.localhost/admin")]
    public async Task ObtencionInfobip_Redireccion302AIpEspecialOSubdominioLocalhost_DebeFallarSinSeguir(
        string ubicacionRedirect)
    {
        int llamadas = 0;
        HttpMessageHandler handler = new HandlerPrueba((_, _) =>
        {
            llamadas++;
            if (llamadas == 1)
            {
                HttpResponseMessage redireccion = new(HttpStatusCode.Found);
                redireccion.Headers.Location = new Uri(ubicacionRedirect);
                return Task.FromResult(redireccion);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3])
            });
        });
        Func<string, CancellationToken, Task<IPAddress[]>> resolverDns =
            (_, _) => Task.FromResult(new[] { IPAddress.Parse("93.184.216.34") });
        ObtencionArchivoInfobip obtencion = CrearObtencion(handler, resolverDns);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            obtencion.DescargarAsync(
                $"{ServidorInfobip}/whatsapp/1/senders/34600/media/abc123",
                tamanoMaximoBytes: 1024,
                CancellationToken.None));

        Assert.Equal(1, llamadas);
    }

    private static ObtencionArchivoInfobip CrearObtencion(HttpMessageHandler handler)
    {
        ConfiguracionClienteInfobip configuracion = new(new Uri(ServidorInfobip), ApiKey);
        return new ObtencionArchivoInfobip(new HttpClient(handler), configuracion);
    }

    private static ObtencionArchivoInfobip CrearObtencion(
        HttpMessageHandler handler,
        Func<string, CancellationToken, Task<IPAddress[]>>? resolverDns)
    {
        ConfiguracionClienteInfobip configuracion = new(new Uri(ServidorInfobip), ApiKey);
        return new ObtencionArchivoInfobip(new HttpClient(handler), configuracion, resolverDns);
    }

    private sealed class HandlerPrueba : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder;

        public HandlerPrueba(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            this.responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return responder(request, cancellationToken);
        }
    }

    private sealed class ContenidoSinLongitud : HttpContent
    {
        private readonly byte[] datos;

        public ContenidoSinLongitud(byte[] datos)
        {
            this.datos = datos;
        }

        protected override Task SerializeToStreamAsync(
            Stream stream,
            TransportContext? context)
        {
            return stream.WriteAsync(datos).AsTask();
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
