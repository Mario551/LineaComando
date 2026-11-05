using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PER.Comandos.LineaComandos.Builder;
using PER.Comandos.LineaComandos.Cola.Resultados;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Builder.Multimedia;
using PER.Mensajeria.Core.Multimedia;

namespace BuilderTest.Multimedia;

public class ProveedoresUrlMultimediaTest
{
    private const string CadenaConexion =
        "Host=localhost;Database=lineacomando;Username=postgres;Password=123456789";

    [Fact]
    public void AgregarProveedorUrlMultimedia_Registro()
    {
        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);

        builder.AgregarProveedorUrlMultimedia<ProveedorFalso>("catalogo");
        builder.AgregarProveedorUrlMultimedia<ProveedorFalso>("bodega");

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        IRegistroProveedoresUrlMultimedia registro =
            proveedor.GetRequiredService<IRegistroProveedoresUrlMultimedia>();

        Assert.Equal(["catalogo", "bodega"], registro.Nombres);
        Assert.Equal("catalogo", registro.Predeterminado);
        Assert.True(registro.Existe("catalogo"));
        Assert.True(registro.Existe("bodega"));
        Assert.False(registro.Existe("otro"));
        Assert.IsType<ProveedorFalso>(
            proveedor.GetRequiredKeyedService<IProveedorUrlMultimedia>("catalogo"));
        Assert.IsType<ProveedorFalso>(
            proveedor.GetRequiredKeyedService<IProveedorUrlMultimedia>("bodega"));
    }

    [Fact]
    public void AgregarProveedorUrlMultimedia_UnicoEsPredeterminado()
    {
        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);

        builder.AgregarProveedorUrlMultimedia<ProveedorFalso>("catalogo", predeterminado: false);

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        IRegistroProveedoresUrlMultimedia registro =
            proveedor.GetRequiredService<IRegistroProveedoresUrlMultimedia>();

        Assert.Equal("catalogo", registro.Predeterminado);
    }

    [Fact]
    public void AgregarProveedorUrlMultimedia_Repetido_DebeFallar()
    {
        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);
        builder.AgregarProveedorUrlMultimedia<ProveedorFalso>("catalogo");

        InvalidOperationException excepcion = Assert.Throws<InvalidOperationException>(
            () => builder.AgregarProveedorUrlMultimedia<ProveedorFalso>("catalogo"));

        Assert.Contains("ya esta registrado", excepcion.Message);
    }

    [Fact]
    public void AgregarProveedorUrlMultimedia_DosPredeterminados_DebeFallar()
    {
        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);
        builder.AgregarProveedorUrlMultimedia<ProveedorFalso>("catalogo", predeterminado: true);

        InvalidOperationException excepcion = Assert.Throws<InvalidOperationException>(
            () => builder.AgregarProveedorUrlMultimedia<ProveedorFalso>(
                "bodega",
                predeterminado: true));

        Assert.Contains("predeterminado", excepcion.Message);
    }

    [Fact]
    public void AgregarProveedorUrlMultimedia_Factoria_DebeResolverPorClave()
    {
        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);
        ProveedorFalso instancia = new();

        builder.AgregarProveedorUrlMultimedia("catalogo", _ => instancia);

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        Assert.Same(
            instancia,
            proveedor.GetRequiredKeyedService<IProveedorUrlMultimedia>("catalogo"));
    }

    [Fact]
    public void ConfigurarMultimediaComando_DebeLeerLaSeccion()
    {
        IConfiguration raiz = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:MultimediaComando:MaximoElementosPorResultado"] = "5",
                ["Mensajeria:MultimediaComando:MaximoMediosPorRespuesta"] = "2",
                ["Mensajeria:MultimediaComando:VerificarUrlAntesDeEnviar"] = "false"
            })
            .Build();

        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);

        builder.ConfigurarMultimediaComando(
            raiz.GetSection("Mensajeria:MultimediaComando"));

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        ConfiguracionMultimediaComando configuracion =
            proveedor.GetRequiredService<ConfiguracionMultimediaComando>();

        Assert.Equal(5, configuracion.MaximoElementosPorResultado);
        Assert.Equal(2, configuracion.MaximoMediosPorRespuesta);
        Assert.False(configuracion.VerificarUrlAntesDeEnviar);
    }

    [Fact]
    public void ConfigurarMultimediaComando_ValoresNoPositivos_DebenFallar()
    {
        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);

        Assert.Throws<ArgumentException>(() => builder.ConfigurarMultimediaComando(
            new ConfiguracionMultimediaComando { MaximoElementosPorResultado = 0 }));
        Assert.Throws<ArgumentException>(() => builder.ConfigurarMultimediaComando(
            new ConfiguracionMultimediaComando { MaximoMediosPorRespuesta = -1 }));

        IConfiguration raiz = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MultimediaComando:MaximoElementosPorResultado"] = "0"
            })
            .Build();
        Assert.Throws<ArgumentException>(() => builder.ConfigurarMultimediaComando(
            raiz.GetSection("MultimediaComando")));
    }

    [SkippableFact]
    public async Task Arranque_ProcesadorMultimediaSinProveedor_DebeFallar()
    {
        ServiceCollection servicios = new();
        LineaComandoBuilder lineaComandoBuilder = new(servicios);
        lineaComandoBuilder.UsePostgresql(CadenaConexion, "arranque_multimedia_test");
        lineaComandoBuilder.AgregarMensajeria(_ => { });
        servicios.AddSingleton<IRegistroProcesadoresSerializacionResultadosComando>(
            new RegistroProcesadoresSerializacionResultadosComando());

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        proveedor.GetRequiredService<IRegistroProcesadoresSerializacionResultadosComando>()
            .Registrar("catalogo listar", new ProcesadorResultadoMultimediaComando());

        Func<IServiceProvider, LineaComandoBuilder, CancellationToken, Task> inicializador =
            Assert.Single(lineaComandoBuilder.InicializadoresExternos);

        InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(
            () => inicializador(proveedor, lineaComandoBuilder, CancellationToken.None));

        Assert.Contains("proveedor de URL multimedia", excepcion.Message);
    }

    [Fact]
    public void Arranque_ProcesadorMultimediaConProveedor_NoDebeFallar()
    {
        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);
        builder.AgregarProveedorUrlMultimedia<ProveedorFalso>("catalogo");
        servicios.AddSingleton<IRegistroProcesadoresSerializacionResultadosComando>(
            new RegistroProcesadoresSerializacionResultadosComando());

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        proveedor.GetRequiredService<IRegistroProcesadoresSerializacionResultadosComando>()
            .Registrar("catalogo listar", new ProcesadorResultadoMultimediaComando());

        VerificacionArranqueMultimedia.Verificar(proveedor);
    }

    [Fact]
    public void PromptSistema_Multimedia_SoloConProveedor()
    {
        ServiceCollection sinProveedor = new();
        new MensajeriaBuilder(sinProveedor);
        using ServiceProvider proveedorSinProveedor = sinProveedor.BuildServiceProvider();
        using (IServiceScope alcance = proveedorSinProveedor.CreateScope())
        {
            ILectorMensajesSalientes lector =
                alcance.ServiceProvider.GetRequiredService<ILectorMensajesSalientes>();
            Assert.DoesNotContain("multimedia", lector.TiposDisponibles);
        }

        ServiceCollection conProveedor = new();
        new MensajeriaBuilder(conProveedor)
            .AgregarProveedorUrlMultimedia<ProveedorFalso>("catalogo");
        using ServiceProvider proveedorConProveedor = conProveedor.BuildServiceProvider();
        using (IServiceScope alcance = proveedorConProveedor.CreateScope())
        {
            ILectorMensajesSalientes lector =
                alcance.ServiceProvider.GetRequiredService<ILectorMensajesSalientes>();
            Assert.Contains("multimedia", lector.TiposDisponibles);
            Assert.Contains(
                "multimedia",
                GeneradorProtocoloTiposMensajeSalida.Crear(lector));
        }
    }

    private sealed class ProveedorFalso : IProveedorUrlMultimedia
    {
        public Task<UrlMultimedia> ObtenerUrlAsync(
            ReferenciaMultimedia referencia,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(UrlMultimedia.NoDisponible("No configurado."));
        }
    }
}
