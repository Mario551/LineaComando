using System.Net;
using Microsoft.Extensions.DependencyInjection;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Entidad.DTO;

namespace BuilderTest.Multimedia;

public class PreparadorUrlMultimediaEnvioTest
{
    private const string NombreProveedor = "catalogo";
    private const string UrlValida = "https://cdn.ejemplo.test/media/foto.jpg";
    private static readonly DateTimeOffset Ahora =
        new(2026, 11, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PrepararUrl_Valida_DebeSustituirUbicacion()
    {
        ProveedorUrlPrueba proveedor = new(_ => UrlMultimedia.Correcta(UrlValida));
        FactoriaHttpPrueba http = new(_ => new HttpResponseMessage(HttpStatusCode.OK));
        PreparadorUrlMultimediaEnvio preparador = CrearPreparador(proveedor, http);
        DTOEnvioMensajePendiente mensaje = CrearMensajeImagen();

        ResultadoPreparacionUrlMultimedia resultado = await preparador.PrepararAsync(
            mensaje,
            CancellationToken.None);

        Assert.True(resultado.Correcta);
        DTOEnvioMensajePendiente preparado = Assert.IsType<DTOEnvioMensajePendiente>(resultado.Mensaje);
        Assert.Equal(UrlValida, preparado.Mensaje.Archivos[0].UbicacionArchivo);
        Assert.Equal("clave-original", mensaje.Mensaje.Archivos[0].UbicacionArchivo);
        Assert.Equal(1, proveedor.Llamadas);
        Assert.Equal(1, http.Llamadas);
        Assert.Equal(
            "clave-original",
            proveedor.UltimaReferencia?.Clave);

        AdaptadorMensajeSalidaInfobip adaptador = new(
            [new EstrategiaAdaptacionMedioInfobip()]);
        var adaptacion = adaptador.Adaptar(preparado);

        Assert.True(adaptacion.Exitosa);
        Assert.Contains(UrlValida, adaptacion.Solicitud!.CuerpoJson, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("no_disponible")]
    [InlineData("http")]
    [InlineData("caducada")]
    [InlineData("demasiado_grande")]
    [InlineData("head_404")]
    [InlineData("head_302")]
    public async Task PrepararUrl_Invalida(string caso)
    {
        ProveedorUrlPrueba proveedor = new(_ => caso switch
        {
            "no_disponible" => UrlMultimedia.NoDisponible("el objeto ya no existe"),
            "http" => UrlMultimedia.Correcta("http://cdn.ejemplo.test/media/foto.jpg"),
            "caducada" => UrlMultimedia.Correcta(
                UrlValida,
                Ahora.AddMinutes(1)),
            "demasiado_grande" => UrlMultimedia.Correcta(
                UrlValida,
                tamanoBytes: PreparadorUrlMultimediaEnvio.LimiteBytesImagen + 1),
            _ => UrlMultimedia.Correcta(UrlValida)
        });
        FactoriaHttpPrueba http = new(_ => caso switch
        {
            "head_404" => new HttpResponseMessage(HttpStatusCode.NotFound),
            "head_302" => new HttpResponseMessage(HttpStatusCode.Found)
            {
                Headers =
                {
                    Location = new Uri("http://127.0.0.1/interno")
                }
            },
            _ => new HttpResponseMessage(HttpStatusCode.OK)
        });
        PreparadorUrlMultimediaEnvio preparador = CrearPreparador(proveedor, http);
        DTOEnvioMensajePendiente mensaje = CrearMensajeImagen();

        ResultadoPreparacionUrlMultimedia resultado = await preparador.PrepararAsync(
            mensaje,
            CancellationToken.None);

        Assert.False(resultado.Correcta);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
        Assert.Equal("clave-original", mensaje.Mensaje.Archivos[0].UbicacionArchivo);
        Assert.Equal(caso is "head_404" or "head_302" ? 1 : 0, http.Llamadas);
    }

    [Fact]
    public async Task PrepararUrl_SegundoArchivoFalla_ElOriginalConservaTodasSusClaves()
    {
        ProveedorUrlPrueba proveedor = new(llamada => llamada == 2
            ? UrlMultimedia.NoDisponible("el objeto ya no existe")
            : UrlMultimedia.Correcta(UrlValida));
        FactoriaHttpPrueba http = new(_ => new HttpResponseMessage(HttpStatusCode.OK));
        PreparadorUrlMultimediaEnvio preparador = CrearPreparador(
            proveedor,
            http,
            verificarUrlAntesDeEnviar: false);
        DTOEnvioMensajePendiente mensaje = CrearMensajeImagen();
        mensaje.Mensaje.Archivos.Add(new DTOArchivoMensaje
        {
            NombreArchivo = "segunda.jpg",
            TipoContenido = "image/jpeg",
            UbicacionArchivo = "clave-segunda",
            ProveedorAlmacenamiento = NombreProveedor
        });

        ResultadoPreparacionUrlMultimedia resultado = await preparador.PrepararAsync(
            mensaje,
            CancellationToken.None);

        Assert.False(resultado.Correcta);
        Assert.Null(resultado.Mensaje);
        Assert.Equal(
            ["clave-original", "clave-segunda"],
            mensaje.Mensaje.Archivos.Select(archivo => archivo.UbicacionArchivo));
    }

    [Fact]
    public async Task PrepararUrl_CadaIntentoPideUrlNueva()
    {
        ProveedorUrlPrueba proveedor = new(_ => UrlMultimedia.Correcta(UrlValida));
        FactoriaHttpPrueba http = new(_ => new HttpResponseMessage(HttpStatusCode.OK));
        PreparadorUrlMultimediaEnvio preparador = CrearPreparador(
            proveedor,
            http,
            verificarUrlAntesDeEnviar: false);

        ResultadoPreparacionUrlMultimedia primero = await preparador.PrepararAsync(
            CrearMensajeImagen(),
            CancellationToken.None);
        ResultadoPreparacionUrlMultimedia segundo = await preparador.PrepararAsync(
            CrearMensajeImagen(),
            CancellationToken.None);

        Assert.True(primero.Correcta);
        Assert.True(segundo.Correcta);
        Assert.Equal(2, proveedor.Llamadas);
        Assert.Equal(0, http.Llamadas);
    }

    private static PreparadorUrlMultimediaEnvio CrearPreparador(
        ProveedorUrlPrueba proveedor,
        FactoriaHttpPrueba http,
        bool verificarUrlAntesDeEnviar = true)
    {
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar(NombreProveedor);

        ServiceCollection servicios = new();
        servicios.AddSingleton<IRegistroProveedoresUrlMultimedia>(registro);
        servicios.AddKeyedScoped<IProveedorUrlMultimedia>(
            NombreProveedor,
            (_, _) => proveedor);
        ServiceProvider proveedorServicios = servicios.BuildServiceProvider();

        return new PreparadorUrlMultimediaEnvio(
            proveedorServicios.GetRequiredService<IServiceScopeFactory>(),
            registro,
            http,
            new ConfiguracionMultimediaComando
            {
                VerificarUrlAntesDeEnviar = verificarUrlAntesDeEnviar
            },
            new RelojPrueba(Ahora));
    }

    private static DTOEnvioMensajePendiente CrearMensajeImagen()
    {
        return new DTOEnvioMensajePendiente
        {
            IDEnvioMensaje = 1,
            Canal = "whatsapp",
            Cuenta = "573000000000",
            TipoDestinatario = "telefono",
            IdentificadorDestinatario = "573001112233",
            Mensaje = new DTOMensajeSaliente
            {
                IDConversacion = 10,
                IDLineaConversacion = 20,
                TipoMensaje = "imagen",
                Contenido = "foto",
                FechaMensaje = Ahora.UtcDateTime,
                Archivos =
                [
                    new DTOArchivoMensaje
                    {
                        NombreArchivo = "foto.jpg",
                        TipoContenido = "image/jpeg",
                        UbicacionArchivo = "clave-original",
                        ProveedorAlmacenamiento = NombreProveedor,
                        IdentificadorExternoArchivo = "entrada:1"
                    }
                ]
            }
        };
    }

    private sealed class ProveedorUrlPrueba : IProveedorUrlMultimedia
    {
        private readonly Func<int, UrlMultimedia> respuesta;
        private int llamadas;

        public ProveedorUrlPrueba(Func<int, UrlMultimedia> respuesta)
        {
            this.respuesta = respuesta;
        }

        public int Llamadas => Volatile.Read(ref llamadas);

        public ReferenciaMultimedia? UltimaReferencia { get; private set; }

        public Task<UrlMultimedia> ObtenerUrlAsync(
            ReferenciaMultimedia referencia,
            CancellationToken cancellationToken)
        {
            int llamada = Interlocked.Increment(ref llamadas);
            UltimaReferencia = referencia;
            return Task.FromResult(respuesta(llamada));
        }
    }

    private sealed class FactoriaHttpPrueba : IHttpClientFactory
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> respuesta;
        private int llamadas;

        public FactoriaHttpPrueba(Func<HttpRequestMessage, HttpResponseMessage> respuesta)
        {
            this.respuesta = respuesta;
        }

        public int Llamadas => Volatile.Read(ref llamadas);

        public HttpClient CreateClient(string name)
        {
            Interlocked.Increment(ref llamadas);
            return new HttpClient(new ManejadorPrueba(respuesta), disposeHandler: false);
        }
    }

    private sealed class ManejadorPrueba : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> respuesta;

        public ManejadorPrueba(Func<HttpRequestMessage, HttpResponseMessage> respuesta)
        {
            this.respuesta = respuesta;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(respuesta(request));
        }
    }

    private sealed class RelojPrueba : TimeProvider
    {
        private readonly DateTimeOffset ahora;

        public RelojPrueba(DateTimeOffset ahora)
        {
            this.ahora = ahora;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return ahora;
        }
    }
}
