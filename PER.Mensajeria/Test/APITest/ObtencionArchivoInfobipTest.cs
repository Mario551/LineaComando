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
                $"{ServidorInfobip}/media/abc123",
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
                $"{ServidorInfobip}/media/abc123",
                tamanoMaximoBytes: 5,
                CancellationToken.None));
    }

    private static ObtencionArchivoInfobip CrearObtencion(HttpMessageHandler handler)
    {
        ConfiguracionClienteInfobip configuracion = new(new Uri(ServidorInfobip), ApiKey);
        return new ObtencionArchivoInfobip(new HttpClient(handler), configuracion);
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
