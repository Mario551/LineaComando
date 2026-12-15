using System.Reflection;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using PER.Comandos.LineaComandos.Builder;
using PER.Comandos.LineaComandos.Comando;
using PER.Comandos.LineaComandos.FactoriaComandos;
using PER.Comandos.LineaComandos.Registro;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Aplicacion.CargarEventosMensajeriaPendientes;
using PER.Mensajeria.Aplicacion.CargarEventosMensajeriaSalidaPendientes;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Entrada;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Salida;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.EnvioVentana;
using PER.Mensajeria.Aplicacion.Infobip.Envio;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Aplicacion.ObtenerMensajeSalidaPendiente;
using PER.Mensajeria.Aplicacion.OrquestarMensajeContexto;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;
using PER.Mensajeria.Aplicacion.RegistrarResultadoEnvioMensaje;
using PER.Mensajeria.Aplicacion.RenovarLineaContexto;
using PER.Mensajeria.Builder.Contexto.EjecutorComandos.LineaComando;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;
using PER.Mensajeria.Servicio.Infobip;
using PER.Mensajeria.Servicio.Mensaje;
using PER.Mensajeria.Servicio.Orquestador;

namespace BuilderTest;

public class MensajeriaBuilderTest
{
    private const string PromptAgentePrueba = "Eres un agente de prueba para mensajeria.";

    [Fact]
    public void ConfigurarPlantillaFueraDeVentana_DebeRegistrarla()
    {
        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);
        ConfiguracionPlantillaFueraDeVentana configuracion = new()
        {
            NombrePlantilla = "test_whatsapp_template_es",
            Idioma = "es",
            Marcadores = _ => ["Mario"]
        };

        builder.ConfigurarPlantillaFueraDeVentana(configuracion);

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        ConfiguracionPlantillaFueraDeVentana registrada = proveedor
            .GetRequiredService<ConfiguracionPlantillaFueraDeVentana>();

        Assert.Same(configuracion, registrada);
        Assert.True(registrada.Configurada);
        Assert.Equal("test_whatsapp_template_es", registrada.NombrePlantilla);
        Assert.Equal("es", registrada.Idioma);

        ArgumentException error = Assert.Throws<ArgumentException>(
            () => builder.ConfigurarPlantillaFueraDeVentana(
                new ConfiguracionPlantillaFueraDeVentana
                {
                    NombrePlantilla = string.Empty,
                    Idioma = "es"
                }));

        Assert.Contains("nombre", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UsarIntencionOpenRouterMiniMax_DebeRegistrarClienteTipadoAdaptadorEIntencion()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);

        builder.UsarIntencionOpenRouter("api-key-prueba", openRouter => openRouter.UsarMiniMax(PromptAgentePrueba, configuracion =>
        {
            configuracion.MaximoTokens = 4321;
            configuracion.Temperatura = 0;
        }));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ConfiguracionMiniMaxOpenRouter configuracion = serviceProvider.GetRequiredService<ConfiguracionMiniMaxOpenRouter>();

        Assert.Equal(4321, configuracion.MaximoTokens);
        Assert.Equal(0, configuracion.Temperatura);
        Assert.Equal(PromptAgentePrueba, configuracion.PromptAgente);
        Assert.IsType<MiniMaxOpenRouterAdaptador>(serviceProvider.GetRequiredService<IOpenRouterModeloAdaptador>());
        Assert.IsType<OpenRouterCliente>(serviceProvider.GetRequiredService<IOpenRouterCliente>());
        Assert.IsType<OpenRouterIntencionContextoServicio>(serviceProvider.GetRequiredService<IIntencionContextoConversacionServicio>());
    }

    [Fact]
    public void UsarMiMo_DebeRegistrarModeloYProveedorPorDefecto()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);

        builder.UsarIntencionOpenRouter("api-key-prueba", openRouter => openRouter.UsarMiMo(PromptAgentePrueba));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ConfiguracionMiMoOpenRouter configuracion =
            serviceProvider.GetRequiredService<ConfiguracionMiMoOpenRouter>();
        ICapacidadesModeloIA capacidades =
            serviceProvider.GetRequiredService<ICapacidadesModeloIA>();

        Assert.Equal("xiaomi/mimo-v2.6-flash", configuracion.Modelo);
        Assert.Equal("xiaomi", configuracion.Proveedor);
        Assert.Equal(1_048_576, configuracion.LimiteVentanaTokens);
        Assert.Equal(PromptAgentePrueba, configuracion.PromptAgente);
        Assert.IsType<MiMoOpenRouterAdaptador>(serviceProvider.GetRequiredService<IOpenRouterModeloAdaptador>());
        Assert.IsType<OpenRouterIntencionContextoServicio>(serviceProvider.GetRequiredService<IIntencionContextoConversacionServicio>());
        Assert.True(capacidades.Imagen);
        Assert.True(capacidades.Audio);
        Assert.True(capacidades.Video);
        Assert.False(capacidades.Documento);
    }

    [Fact]
    public void UsarMiniMax_SigueFuncionando()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);

        builder.UsarIntencionOpenRouter("api-key-prueba", openRouter => openRouter.UsarMiniMax(PromptAgentePrueba));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ConfiguracionMiniMaxOpenRouter configuracion =
            serviceProvider.GetRequiredService<ConfiguracionMiniMaxOpenRouter>();
        ICapacidadesModeloIA capacidades =
            serviceProvider.GetRequiredService<ICapacidadesModeloIA>();

        Assert.Equal("minimax/minimax-m3", configuracion.Modelo);
        Assert.Equal("minimax", configuracion.Proveedor);
        Assert.Equal(1_000_000, configuracion.LimiteVentanaTokens);
        Assert.IsType<MiniMaxOpenRouterAdaptador>(serviceProvider.GetRequiredService<IOpenRouterModeloAdaptador>());
        Assert.True(capacidades.Imagen);
        Assert.False(capacidades.Audio);
        Assert.True(capacidades.Video);
        Assert.False(capacidades.Documento);
    }

    [Fact]
    public void CapacidadesModelo_Configurables()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);

        builder.UsarIntencionOpenRouter(
            "api-key-prueba",
            openRouter => openRouter.UsarMiMo(PromptAgentePrueba, configuracion =>
            {
                configuracion.Capacidades.Audio = false;
                configuracion.Capacidades.Documento = true;
            }));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ICapacidadesModeloIA capacidades =
            serviceProvider.GetRequiredService<ICapacidadesModeloIA>();

        Assert.True(capacidades.Imagen);
        Assert.False(capacidades.Audio);
        Assert.True(capacidades.Video);
        Assert.True(capacidades.Documento);
    }

    [Fact]
    public void UsarIntencionOpenCode_CapacidadesPorDefectoSoloTexto()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);

        ConfigurarOpenCode(builder);

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ICapacidadesModeloIA capacidades =
            serviceProvider.GetRequiredService<ICapacidadesModeloIA>();

        Assert.False(capacidades.Imagen);
        Assert.False(capacidades.Audio);
        Assert.False(capacidades.Video);
        Assert.False(capacidades.Documento);
    }

    [Fact]
    public void UsarIntencionOpenCode_DebeRegistrarClienteTipadoAdaptadorEIntencion()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);

        builder.UsarIntencionOpenCode(
            PromptAgentePrueba,
            "mensajeria-contexto",
            configuracion =>
            {
                configuracion.Servidor =
                    new Uri("http://opencode:4096");
                configuracion.AutenticacionBasica =
                    new ConfiguracionAutenticacionBasicaOpenCode(
                        "opencode",
                        "clave-secreta");
                configuracion.Timeout = TimeSpan.FromMinutes(4);
            });

        using ServiceProvider serviceProvider =
            servicios.BuildServiceProvider();
        ConfiguracionIntencionOpenCode configuracion = serviceProvider
            .GetRequiredService<ConfiguracionIntencionOpenCode>();
        OpenCodeCliente cliente = Assert.IsType<OpenCodeCliente>(
            serviceProvider.GetRequiredService<IOpenCodeCliente>());
        HttpClient httpClient = ObtenerHttpClient(cliente);

        Assert.Equal(PromptAgentePrueba, configuracion.PromptAgente);
        Assert.Equal("mensajeria-contexto", configuracion.NombreAgente);
        Assert.Equal(TimeSpan.FromMinutes(4), configuracion.Timeout);
        Assert.Equal(
            new Uri("http://opencode:4096/"),
            httpClient.BaseAddress);
        Assert.Equal(TimeSpan.FromMinutes(4), httpClient.Timeout);
        Assert.Equal(
            "Basic",
            httpClient.DefaultRequestHeaders.Authorization?.Scheme);
        string credenciales = Encoding.UTF8.GetString(
            Convert.FromBase64String(
                httpClient.DefaultRequestHeaders.Authorization!.Parameter!));
        Assert.Equal("opencode:clave-secreta", credenciales);
        Assert.IsType<OpenCodeAgenteAdaptador>(
            serviceProvider.GetRequiredService<IOpenCodeAgenteAdaptador>());
        Assert.IsType<OpenCodeIntencionContextoServicio>(
            serviceProvider.GetRequiredService<
                IIntencionContextoConversacionServicio>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UsarIntencionOpenCode_PromptInvalido_DebeFallar(
        string? promptAgente)
    {
        ServiceCollection servicios = new();
        ContextoMensajeriaBuilder builder = new(servicios);

        Assert.ThrowsAny<ArgumentException>(() =>
            builder.UsarIntencionOpenCode(
                promptAgente!,
                "mensajeria-contexto",
                _ => { }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UsarIntencionOpenCode_AgenteInvalido_DebeFallar(
        string? agente)
    {
        ServiceCollection servicios = new();
        ContextoMensajeriaBuilder builder = new(servicios);

        Assert.ThrowsAny<ArgumentException>(() =>
            builder.UsarIntencionOpenCode(
                PromptAgentePrueba,
                agente!,
                _ => { }));
    }

    [Fact]
    public void UsarIntencionOpenCode_SinServidor_DebeFallar()
    {
        ServiceCollection servicios = new();
        ContextoMensajeriaBuilder builder = new(servicios);

        InvalidOperationException excepcion =
            Assert.Throws<InvalidOperationException>(() =>
                builder.UsarIntencionOpenCode(
                    PromptAgentePrueba,
                    "mensajeria-contexto",
                    configuracion =>
                        configuracion.AutenticacionBasica =
                            new ConfiguracionAutenticacionBasicaOpenCode(
                                "opencode",
                                "clave")));

        Assert.Contains(
            "servidor",
            excepcion.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UsarIntencionOpenCode_SinAutenticacion_DebeFallar()
    {
        ServiceCollection servicios = new();
        ContextoMensajeriaBuilder builder = new(servicios);

        InvalidOperationException excepcion =
            Assert.Throws<InvalidOperationException>(() =>
                builder.UsarIntencionOpenCode(
                    PromptAgentePrueba,
                    "mensajeria-contexto",
                    configuracion =>
                        configuracion.Servidor =
                            new Uri("http://opencode:4096")));

        Assert.Contains(
            "autenticacion",
            excepcion.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UsarIntencionOpenCode_DespuesDeOpenRouter_DebeReemplazarIntencion()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);
        builder.UsarIntencionOpenRouter(
            "api-key-prueba",
            openRouter => openRouter.UsarMiniMax(
                PromptAgentePrueba));

        ConfigurarOpenCode(builder);

        using ServiceProvider serviceProvider =
            servicios.BuildServiceProvider();
        Assert.IsType<OpenCodeIntencionContextoServicio>(
            serviceProvider.GetRequiredService<
                IIntencionContextoConversacionServicio>());
    }

    [Fact]
    public void UsarIntencionPersonalizada_DespuesDeOpenCode_DebeReemplazarIntencion()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);
        ConfigurarOpenCode(builder);

        builder.UsarIntencion<IntencionPersonalizadaPrueba>();

        using ServiceProvider serviceProvider =
            servicios.BuildServiceProvider();
        Assert.IsType<IntencionPersonalizadaPrueba>(
            serviceProvider.GetRequiredService<
                IIntencionContextoConversacionServicio>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UsarIntencionOpenRouterMiniMax_PromptInvalido_DebeFallar(string? promptAgente)
    {
        ServiceCollection servicios = new();
        ContextoMensajeriaBuilder builder = new(servicios);

        Assert.ThrowsAny<ArgumentException>(() =>
            builder.UsarIntencionOpenRouter(
                "api-key-prueba",
                openRouter => openRouter.UsarMiniMax(promptAgente!)));
    }

    [Fact]
    public void UsarIntencionOpenRouter_SinModelo_DebeFallar()
    {
        ServiceCollection servicios = new();
        ContextoMensajeriaBuilder builder = new(servicios);

        InvalidOperationException excepcion = Assert.Throws<InvalidOperationException>(() =>
            builder.UsarIntencionOpenRouter("api-key-prueba", _ => { }));

        Assert.Contains("adapter de modelo", excepcion.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UsarIntencionPersonalizada_DespuesDeOpenRouter_DebeReemplazarContratoDeIntencion()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);
        builder.UsarIntencionOpenRouter(
            "api-key-prueba",
            openRouter => openRouter.UsarMiniMax(PromptAgentePrueba));

        builder.UsarIntencion<IntencionPersonalizadaPrueba>();

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        Assert.IsType<IntencionPersonalizadaPrueba>(serviceProvider.GetRequiredService<IIntencionContextoConversacionServicio>());
    }

    [Fact]
    public void AgregarWorkerOrquestador_DebeRegistrarHostedService()
    {
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(builder => builder.AgregarWorkerOrquestador());

        Assert.Contains(servicios, descriptor => descriptor.ServiceType == typeof(IHostedService));
        Assert.Contains(servicios, descriptor => descriptor.ServiceType == typeof(ICompactacionContextoConversacionAplicacion));
        Assert.Contains(servicios, descriptor => descriptor.ServiceType == typeof(IRenovarLineaContextoAplicacion));
        Assert.Contains(servicios, descriptor => descriptor.ServiceType == typeof(IEjecucionComandoContextoAplicacion));
    }

    [Fact]
    public void AgregarWorkerOrquestador_DebeRegistrarWorkerNotificaciones()
    {
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(builder => builder.AgregarWorkerOrquestador());

        Assert.Contains(
            servicios,
            descriptor => descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(NotificacionAdministradorWorker));
    }

    [Fact]
    public void MensajeriaBuilder_SinPasarela_DebeUsarPasarelaLog()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();

        servicios.AgregarMensajeria(_ => { });

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        Assert.IsType<PasarelaNotificacionAdministradorLog>(
            proveedor.GetRequiredService<IPasarelaNotificacionAdministrador>());
    }

    [Fact]
    public void AgregarPasarelaNotificacionAdministrador_DebeSustituirLaDeLog()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();

        servicios.AgregarMensajeria(builder =>
            builder.AgregarPasarelaNotificacionAdministrador<PasarelaPrueba>());

        Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType == typeof(IPasarelaNotificacionAdministrador));

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        Assert.IsType<PasarelaPrueba>(
            proveedor.GetRequiredService<IPasarelaNotificacionAdministrador>());
    }

    [Theory]
    [InlineData("MaximoIntentos", 0)]
    [InlineData("MaximoIntentos", -1)]
    [InlineData("EsperaReintento", 0)]
    [InlineData("EsperaReintento", -1)]
    [InlineData("IntervaloSondeo", 0)]
    [InlineData("IntervaloSondeo", -1)]
    [InlineData("TamanoLote", 0)]
    [InlineData("TamanoLote", -1)]
    public void ConfigurarNotificacionAdministrador_ValoresInvalidos_DebeFallar(
        string propiedad,
        int valor)
    {
        ConfiguracionNotificacionAdministrador configuracion = new();

        switch (propiedad)
        {
            case nameof(ConfiguracionNotificacionAdministrador.MaximoIntentos):
                configuracion.MaximoIntentos = valor;
                break;
            case nameof(ConfiguracionNotificacionAdministrador.EsperaReintento):
                configuracion.EsperaReintento = TimeSpan.FromSeconds(valor);
                break;
            case nameof(ConfiguracionNotificacionAdministrador.IntervaloSondeo):
                configuracion.IntervaloSondeo = TimeSpan.FromSeconds(valor);
                break;
            case nameof(ConfiguracionNotificacionAdministrador.TamanoLote):
                configuracion.TamanoLote = valor;
                break;
            default:
                throw new InvalidOperationException($"Propiedad no soportada: {propiedad}.");
        }

        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);

        Assert.ThrowsAny<ArgumentException>(() =>
            builder.ConfigurarNotificacionAdministrador(configuracion));
    }

    [Fact]
    public void AgregarWorkerMensajeria_DebeRegistrarComunicacionSingletonYWorkerUnaVez()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();

        servicios.AgregarMensajeria(builder =>
        {
            builder.AgregarWorkerMensajeria<ComunicacionMensajeriaPrueba>();
            builder.AgregarWorkerMensajeria<ComunicacionMensajeriaPrueba>();
        });

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        ComunicacionMensajeriaPrueba comunicacion = proveedor
            .GetRequiredService<ComunicacionMensajeriaPrueba>();
        IComunicacionMensajeriaAPI contrato = proveedor
            .GetRequiredService<IComunicacionMensajeriaAPI>();
        List<IHostedService> hostedServices = proveedor.GetServices<IHostedService>().ToList();

        Assert.Same(comunicacion, contrato);
        Assert.Single(hostedServices, servicio => servicio is MensajeriaWorker);
        Assert.Equal(
            ServiceLifetime.Singleton,
            ObtenerDescriptor(servicios, typeof(IMensajeServicio)).Lifetime);
    }

    [Fact]
    public void AgregarWorkerMensajeriaEntradaInfobip_DebeRegistrarSoloRecepcion()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();

        servicios.AgregarMensajeria(builder =>
            builder.AgregarWorkerMensajeriaEntradaInfobip());

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        ComunicacionInfobipServicio comunicacion = proveedor
            .GetRequiredService<ComunicacionInfobipServicio>();

        Assert.Same(
            comunicacion,
            proveedor.GetRequiredService<IRecepcionMensajeriaAPI>());
        Assert.Same(
            comunicacion,
            proveedor.GetRequiredService<IConfirmacionMensajeEntranteAPI>());
        Assert.Same(
            comunicacion,
            proveedor.GetRequiredService<IRecepcionWebhookInfobipAPI>());
        Assert.Empty(proveedor.GetServices<IEnvioMensajeriaAPI>());
        Assert.Empty(proveedor.GetServices<IInfobipWhatsAppCliente>());
        Assert.Single(
            proveedor.GetServices<IHostedService>(),
            servicio => servicio is MensajeriaWorker);
    }

    [Fact]
    public void MensajeriaBuilder_DebeRegistrarEstrategias()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();

        servicios.AgregarMensajeria(builder =>
            builder.AgregarWorkerMensajeriaEntradaInfobip());

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        using IServiceScope alcance = proveedor.CreateScope();
        List<IEstrategiaConversionMensajeInfobip> estrategias = alcance.ServiceProvider
            .GetServices<IEstrategiaConversionMensajeInfobip>()
            .ToList();

        Assert.Collection(
            estrategias,
            estrategia => Assert.IsType<ConversionTextoInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionUbicacionInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionMedioInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionContactoInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionReaccionInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionRespuestaInteractivaInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionFormularioInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionStickerInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionPedidoInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionConfirmacionPagoInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionPermisoLlamadaInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionAutenticacionInfobip>(estrategia),
            estrategia => Assert.IsType<ConversionNoSoportadoInfobip>(estrategia));
        Assert.IsType<ConvertidorMensajeEntranteInfobipServicio>(
            alcance.ServiceProvider
                .GetRequiredService<IConvertidorMensajeEntranteInfobipServicio>());
    }

    [Fact]
    public void EstrategiaDelHost_DebeAtenderSuTipo()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        servicios.AddScoped<IEstrategiaConversionMensajeInfobip, EstrategiaTipoNuevoPrueba>();

        servicios.AgregarMensajeria(builder =>
            builder.AgregarWorkerMensajeriaEntradaInfobip());

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        using IServiceScope alcance = proveedor.CreateScope();
        IConvertidorMensajeEntranteInfobipServicio convertidor = alcance.ServiceProvider
            .GetRequiredService<IConvertidorMensajeEntranteInfobipServicio>();

        WebhookReceiptInfobip recepcion = new()
        {
            From = "573163432479",
            To = "573213155912",
            IntegrationType = "WHATSAPP",
            ReceivedAt = new DateTime(2026, 8, 4, 22, 17, 49, DateTimeKind.Unspecified),
            MessageId = "message-new-type",
            RecordCreatedAt = new DateTime(2026, 8, 4, 22, 17, 49, DateTimeKind.Unspecified)
        };
        recepcion.InboundMessageInfobip = new InboundMessageInfobip
        {
            Type = "NEW_TYPE",
            RecordCreatedAt = recepcion.RecordCreatedAt,
            WebhookReceiptInfobip = recepcion
        };

        ResultadoConversionMensajeEntranteInfobip resultado =
            convertidor.Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        Assert.Equal("pedido", resultado.Solicitud!.Mensaje.TipoMensaje);
        Assert.Empty(resultado.Solicitud.Mensaje.DatosProveedor);
    }

    [Fact]
    public void AgregarWorkerMensajeriaInfobip_DebeRegistrarRecepcionEnvioYClienteTipado()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();

        servicios.AgregarMensajeria(builder =>
            builder.AgregarWorkerMensajeriaInfobip(
                new Uri("https://api.infobip.com"),
                "api-key-prueba",
                configuracion => configuracion.Timeout = TimeSpan.FromSeconds(18)));

        using ServiceProvider proveedor = servicios.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true
            });
        ComunicacionInfobipServicio comunicacion = proveedor
            .GetRequiredService<ComunicacionInfobipServicio>();
        ConfiguracionClienteInfobip configuracion = proveedor
            .GetRequiredService<ConfiguracionClienteInfobip>();
        IInfobipWhatsAppCliente cliente = proveedor
            .GetRequiredService<IInfobipWhatsAppCliente>();

        Assert.Same(
            comunicacion,
            proveedor.GetRequiredService<IRecepcionMensajeriaAPI>());
        Assert.Same(
            comunicacion,
            proveedor.GetRequiredService<IEnvioMensajeriaAPI>());
        Assert.IsType<InfobipWhatsAppCliente>(cliente);
        Assert.IsType<AdaptadorMensajeSalidaInfobip>(
            proveedor.GetRequiredService<IAdaptadorMensajeSalidaInfobip>());
        Assert.Equal(TimeSpan.FromSeconds(18), configuracion.Timeout);
        Assert.Equal(
            ServiceLifetime.Scoped,
            ObtenerDescriptor(
                servicios,
                typeof(IRegistrarIntentoEnvioInfobipAplicacion)).Lifetime);
        Assert.Single(
            proveedor.GetServices<IHostedService>(),
            servicio => servicio is MensajeriaWorker);
    }

    [Fact]
    public void AgregarWorkerMensajeriaInfobip_ConSalidaPersonalizada_DebeFallar()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        servicios.AgregarMensajeria(builder =>
            builder.AgregarWorkerMensajeria<ComunicacionMensajeriaPrueba>());
        MensajeriaBuilder builder = new(servicios);

        InvalidOperationException excepcion = Assert.Throws<InvalidOperationException>(() =>
            builder.AgregarWorkerMensajeriaInfobip(
                new Uri("https://api.infobip.com"),
                "api-key-prueba"));

        Assert.Contains(
            "salida",
            excepcion.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AgregarMensajeriaYWorkerInfobip_DebeDeshabilitarAutoRedirectEnClientesHttp()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        servicios.AgregarMensajeria(builder =>
            builder.AgregarWorkerMensajeriaInfobip(
                new Uri("https://api.infobip.com"),
                "api-key-prueba"));

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        IHttpMessageHandlerFactory factoria = proveedor.GetRequiredService<IHttpMessageHandlerFactory>();

        string[] nombresClientes =
        [
            PreparadorUrlMultimediaEnvio.NombreClienteHttp,
            typeof(ObtencionArchivoInfobip).Name
        ];

        foreach (string nombreCliente in nombresClientes)
        {
            using HttpMessageHandler handler = factoria.CreateHandler(nombreCliente);
            HttpMessageHandler? actual = handler;
            while (actual is DelegatingHandler delegatingHandler)
            {
                actual = delegatingHandler.InnerHandler;
            }

            SocketsHttpHandler primario = Assert.IsType<SocketsHttpHandler>(actual);
            Assert.False(primario.AllowAutoRedirect);
        }
    }

    [Fact]
    public async Task AgregarWorkerMensajeriaInfobip_DebeConfigurarProteccionRedireccionesYDnsRebinding()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        servicios.AgregarMensajeria(builder =>
            builder.AgregarWorkerMensajeriaInfobip(
                new Uri("https://api.infobip.com"),
                "api-key-prueba"));

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        IHttpMessageHandlerFactory factoriaHandler =
            proveedor.GetRequiredService<IHttpMessageHandlerFactory>();
        IHttpClientFactory factoriaCliente =
            proveedor.GetRequiredService<IHttpClientFactory>();

        using HttpMessageHandler handlerInfobip =
            factoriaHandler.CreateHandler(nameof(IInfobipWhatsAppCliente));
        HttpMessageHandler? actualInfobip = handlerInfobip;
        while (actualInfobip is DelegatingHandler delegatingInfobip)
        {
            actualInfobip = delegatingInfobip.InnerHandler;
        }

        SocketsHttpHandler primarioInfobip = Assert.IsType<SocketsHttpHandler>(actualInfobip);
        Assert.False(primarioInfobip.AllowAutoRedirect);

        using HttpMessageHandler handlerObtencion =
            factoriaHandler.CreateHandler(typeof(ObtencionArchivoInfobip).Name);
        HttpMessageHandler? actualObtencion = handlerObtencion;
        while (actualObtencion is DelegatingHandler delegatingObtencion)
        {
            actualObtencion = delegatingObtencion.InnerHandler;
        }

        SocketsHttpHandler primarioObtencion = Assert.IsType<SocketsHttpHandler>(actualObtencion);
        Assert.False(primarioObtencion.AllowAutoRedirect);
        Assert.NotNull(primarioObtencion.ConnectCallback);

        using HttpClient clienteObtencion =
            factoriaCliente.CreateClient(typeof(ObtencionArchivoInfobip).Name);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            clienteObtencion.GetAsync("https://127.0.0.1:1/test"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            clienteObtencion.GetAsync("https://localhost:1/test"));
    }

    [Fact]
    public void AgregarMensajeria_DebeRegistrarCiclosDeVidaDelOrquestador()
    {
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(_ => { });

        Assert.Equal(
            ServiceLifetime.Singleton,
            ObtenerDescriptor(servicios, typeof(IOrquestadorContextoServicio)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Singleton,
            ObtenerDescriptor(servicios, typeof(IUnitOfWorkFactory)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Scoped,
            ObtenerDescriptor(servicios, typeof(IUnitOfWork)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Singleton,
            ObtenerDescriptor(servicios, typeof(IMensajeServicio)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Singleton,
            ObtenerDescriptor(servicios, typeof(IColaEventosMensajeriaEntradaServicio)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Singleton,
            ObtenerDescriptor(servicios, typeof(IColaEventosMensajeriaSalidaServicio)).Lifetime);

        Type[] aplicacionesScoped =
        [
            typeof(ICargarEventosMensajeriaPendientesAplicacion),
            typeof(ICargarEventosMensajeriaSalidaPendientesAplicacion),
            typeof(IRegistrarMensajeEntranteAplicacion),
            typeof(IRegistrarMensajeSalidaAplicacion),
            typeof(IObtenerMensajeSalidaPendienteAplicacion),
            typeof(IRegistrarResultadoEnvioMensajeAplicacion),
            typeof(IOrquestarMensajeContextoAplicacion),
            typeof(IRegistrarContextoIAAplicacion),
            typeof(IEjecucionComandoContextoAplicacion),
            typeof(ICompactacionContextoConversacionAplicacion),
            typeof(IRenovarLineaContextoAplicacion),
            typeof(IContextoConversacionServicio)
        ];

        Assert.All(
            aplicacionesScoped,
            tipoServicio => Assert.Equal(
                ServiceLifetime.Scoped,
                ObtenerDescriptor(servicios, tipoServicio).Lifetime));
    }

    [Fact]
    public async Task AgregarMensajeria_DebeResolverSingletonsSinCapturarServiciosScoped()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        servicios.AgregarMensajeria(_ => { });

        await using ServiceProvider serviceProvider = servicios.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true
            });

        IOrquestadorContextoServicio primerOrquestador = serviceProvider
            .GetRequiredService<IOrquestadorContextoServicio>();
        IOrquestadorContextoServicio segundoOrquestador = serviceProvider
            .GetRequiredService<IOrquestadorContextoServicio>();
        IUnitOfWorkFactory primeraFactory = serviceProvider.GetRequiredService<IUnitOfWorkFactory>();
        IUnitOfWorkFactory segundaFactory = serviceProvider.GetRequiredService<IUnitOfWorkFactory>();
        IMensajeServicio primerMensajeServicio = serviceProvider.GetRequiredService<IMensajeServicio>();
        IMensajeServicio segundoMensajeServicio = serviceProvider.GetRequiredService<IMensajeServicio>();

        Assert.Same(primerOrquestador, segundoOrquestador);
        Assert.Same(primeraFactory, segundaFactory);
        Assert.Same(primerMensajeServicio, segundoMensajeServicio);
    }

    [Fact]
    public void AgregarMensajeria_DebeRegistrarConfiguracionOrquestadorPredeterminada()
    {
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(_ => { });

        ServiceDescriptor descriptor = ObtenerDescriptor(
            servicios,
            typeof(ConfiguracionOrquestadorContexto));
        ConfiguracionOrquestadorContexto configuracion = Assert.IsType<ConfiguracionOrquestadorContexto>(
            descriptor.ImplementationInstance);

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Equal(16, configuracion.MaximoConversacionesConcurrentes);
    }

    [Fact]
    public void AgregarMensajeria_DebeRegistrarConfiguracionAgrupacionPredeterminada()
    {
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(_ => { });

        ServiceDescriptor descriptor = ObtenerDescriptor(
            servicios,
            typeof(ConfiguracionAgrupacionMensajesEntrada));
        ConfiguracionAgrupacionMensajesEntrada configuracion =
            Assert.IsType<ConfiguracionAgrupacionMensajesEntrada>(
                descriptor.ImplementationInstance);

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Equal(TimeSpan.FromSeconds(2), configuracion.TiempoInactividad);
        Assert.Equal(10, configuracion.CantidadMaximaMensajesPorLote);
    }

    [Fact]
    public void ConfigurarAgrupacionMensajesEntrada_DebeReemplazarConfiguracionPredeterminada()
    {
        ServiceCollection servicios = new();
        ConfiguracionAgrupacionMensajesEntrada configuracionEsperada = new()
        {
            TiempoInactividad = TimeSpan.FromMilliseconds(750),
            CantidadMaximaMensajesPorLote = 4
        };

        servicios.AgregarMensajeria(builder =>
            builder.ConfigurarAgrupacionMensajesEntrada(configuracionEsperada));

        ServiceDescriptor descriptor = ObtenerDescriptor(
            servicios,
            typeof(ConfiguracionAgrupacionMensajesEntrada));

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Same(configuracionEsperada, descriptor.ImplementationInstance);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ConfigurarContextoConversacion_MaximoIteracionesInvalido_DebeFallar(int maximoIteraciones)
    {
        ServiceCollection servicios = new();

        ArgumentOutOfRangeException excepcion = Assert.Throws<ArgumentOutOfRangeException>(() =>
            servicios.AgregarMensajeria(builder =>
                builder.ConfigurarContextoConversacion(new ConfiguracionContextoConversacion
                {
                    MaximoIteraciones = maximoIteraciones
                })));

        Assert.Equal(nameof(ConfiguracionContextoConversacion.MaximoIteraciones), excepcion.ParamName);
        Assert.Contains(maximoIteraciones.ToString(), excepcion.Message);
    }

    [Fact]
    public void ConfigurarContextoConversacion_MaximoIteracionesValido_DebeRegistrarse()
    {
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(builder =>
            builder.ConfigurarContextoConversacion(new ConfiguracionContextoConversacion
            {
                MaximoIteraciones = 8
            }));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ConfiguracionContextoConversacion configuracion = serviceProvider
            .GetRequiredService<ConfiguracionContextoConversacion>();

        Assert.Equal(8, configuracion.MaximoIteraciones);
    }

    [Fact]
    public void ConfigurarTiposMensajeEntrada_DesdeConfiguracion_DebeLeerDesactivados()
    {
        IConfiguration seccion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TiposMensajeEntrada:Desactivados:0"] = TipoMensajeConstante.Pedido,
                ["TiposMensajeEntrada:Desactivados:1"] = TipoMensajeConstante.PermisoLlamada
            })
            .Build()
            .GetSection("TiposMensajeEntrada");
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(builder =>
            builder.ConfigurarTiposMensajeEntrada(seccion));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ConfiguracionTiposMensajeEntrada configuracion = serviceProvider
            .GetRequiredService<ConfiguracionTiposMensajeEntrada>();

        Assert.Equal(2, configuracion.Desactivados.Count);
        Assert.True(configuracion.EstaDesactivado(TipoMensajeConstante.Pedido));
        Assert.True(configuracion.EstaDesactivado(TipoMensajeConstante.PermisoLlamada));
        Assert.False(configuracion.EstaDesactivado(TipoMensajeConstante.Texto));
        Assert.False(configuracion.EstaDesactivado(TipoMensajeConstante.Imagen));
        Assert.False(configuracion.EstaDesactivado(TipoMensajeConstante.Reaccion));
        Assert.False(configuracion.OrquestarReacciones);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfigurarTiposMensajeEntrada_SeccionAusenteOVacia_DebeTenerTodosActivos(
        bool crearSeccionVacia)
    {
        ConfigurationBuilder constructor = new();
        if (crearSeccionVacia)
        {
            constructor.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TiposMensajeEntrada:Desactivados"] = string.Empty
            });
        }

        IConfiguration raiz = constructor.Build();
        IConfiguration seccion = crearSeccionVacia
            ? raiz.GetSection("TiposMensajeEntrada")
            : raiz.GetSection("SeccionAusente");
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(builder =>
            builder.ConfigurarTiposMensajeEntrada(seccion));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ConfiguracionTiposMensajeEntrada configuracion = serviceProvider
            .GetRequiredService<ConfiguracionTiposMensajeEntrada>();

        Assert.Empty(configuracion.Desactivados);
        foreach (string tipo in TipoMensajeConstante.Todos)
        {
            Assert.False(configuracion.EstaDesactivado(tipo));
        }

        Assert.False(configuracion.OrquestarReacciones);
    }

    [Theory]
    [InlineData("pedidos")]
    [InlineData(TipoMensajeConstante.Texto)]
    [InlineData(TipoMensajeConstante.NoSoportado)]
    public void ConfigurarTiposMensajeEntrada_TipoNoValido_DebeFallarAlConfigurar(
        string tipo)
    {
        ServiceCollection servicios = new();
        ConfiguracionTiposMensajeEntrada configuracion = new()
        {
            Desactivados = new HashSet<string>(StringComparer.Ordinal) { tipo }
        };

        ArgumentException excepcion = Assert.Throws<ArgumentException>(() =>
            servicios.AgregarMensajeria(builder =>
                builder.ConfigurarTiposMensajeEntrada(configuracion)));

        Assert.Contains(tipo, excepcion.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigurarTiposMensajeEntrada_OrquestarReacciones_DebeLeerse()
    {
        IConfiguration seccion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TiposMensajeEntrada:OrquestarReacciones"] = "true"
            })
            .Build()
            .GetSection("TiposMensajeEntrada");
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(builder =>
            builder.ConfigurarTiposMensajeEntrada(seccion));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ConfiguracionTiposMensajeEntrada configuracion = serviceProvider
            .GetRequiredService<ConfiguracionTiposMensajeEntrada>();

        Assert.True(configuracion.OrquestarReacciones);
        Assert.Empty(configuracion.Desactivados);
    }

    [Fact]
    public void ConfigurarTiposMensajeSalida_DesdeConfiguracion_DebeLeerDesactivados()
    {
        IConfiguration seccion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TiposMensajeSalida:Desactivados:0"] = TipoMensajeConstante.Botones,
                ["TiposMensajeSalida:Desactivados:1"] = TipoMensajeConstante.Lista
            })
            .Build()
            .GetSection("TiposMensajeSalida");
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(builder =>
            builder.ConfigurarTiposMensajeSalida(seccion));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ConfiguracionTiposMensajeSalida configuracion = serviceProvider
            .GetRequiredService<ConfiguracionTiposMensajeSalida>();

        Assert.Equal(2, configuracion.Desactivados.Count);
        Assert.True(configuracion.EstaDesactivado(TipoMensajeConstante.Botones));
        Assert.True(configuracion.EstaDesactivado(TipoMensajeConstante.Lista));
        Assert.False(configuracion.EstaDesactivado(TipoMensajeConstante.Texto));

        ILectorMensajesSalientes lector = serviceProvider
            .GetRequiredService<ILectorMensajesSalientes>();
        Assert.Contains(TipoMensajeConstante.Texto, lector.TiposDisponibles);
        Assert.Contains(TipoMensajeConstante.Contacto, lector.TiposDisponibles);
        Assert.DoesNotContain(TipoMensajeConstante.Botones, lector.TiposDisponibles);
        Assert.DoesNotContain(TipoMensajeConstante.Lista, lector.TiposDisponibles);
    }

    [Fact]
    public void ConfigurarTiposMensajeSalida_SeccionAusenteOVacia_DebeTenerTodosActivos()
    {
        IConfiguration raiz = new ConfigurationBuilder().Build();
        ServiceCollection servicios = new();

        servicios.AgregarMensajeria(builder =>
            builder.ConfigurarTiposMensajeSalida(raiz.GetSection("SeccionAusente")));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        ConfiguracionTiposMensajeSalida configuracion = serviceProvider
            .GetRequiredService<ConfiguracionTiposMensajeSalida>();
        ILectorMensajesSalientes lector = serviceProvider
            .GetRequiredService<ILectorMensajesSalientes>();

        Assert.Empty(configuracion.Desactivados);
        Assert.Equal(5, lector.TiposDisponibles.Count);
    }

    [Theory]
    [InlineData(TipoMensajeConstante.Texto)]
    [InlineData(" ")]
    public void ConfigurarTiposMensajeSalida_ValorNoValido_DebeFallarAlConfigurar(
        string tipo)
    {
        ServiceCollection servicios = new();
        ConfiguracionTiposMensajeSalida configuracion = new()
        {
            Desactivados = new HashSet<string>(StringComparer.Ordinal) { tipo }
        };

        Assert.Throws<ArgumentException>(() =>
            servicios.AgregarMensajeria(builder =>
                builder.ConfigurarTiposMensajeSalida(configuracion)));
    }

    [Theory]
    [InlineData("encuesta")]
    [InlineData(TipoMensajeConstante.Imagen)]
    public void ConfigurarTiposMensajeSalida_TipoSinEstrategia_DebeFallarAlResolverLector(
        string tipo)
    {
        ServiceCollection servicios = new();
        ConfiguracionTiposMensajeSalida configuracion = new()
        {
            Desactivados = new HashSet<string>(StringComparer.Ordinal) { tipo }
        };
        servicios.AgregarMensajeria(builder =>
            builder.ConfigurarTiposMensajeSalida(configuracion));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        using IServiceScope scope = serviceProvider.CreateScope();
        ArgumentException excepcion = Assert.Throws<ArgumentException>(() =>
            scope.ServiceProvider.GetRequiredService<ILectorMensajesSalientes>());

        Assert.Contains(tipo, excepcion.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigurarOrquestadorContexto_DebeReemplazarConfiguracionPredeterminada()
    {
        ServiceCollection servicios = new();
        ConfiguracionOrquestadorContexto configuracionEsperada = new()
        {
            MaximoConversacionesConcurrentes = 5
        };

        servicios.AgregarMensajeria(builder =>
            builder.ConfigurarOrquestadorContexto(configuracionEsperada));

        ServiceDescriptor descriptor = ObtenerDescriptor(
            servicios,
            typeof(ConfiguracionOrquestadorContexto));

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Same(configuracionEsperada, descriptor.ImplementationInstance);
    }

    [Fact]
    public void UsarEjecutorLineaComando_DebeRegistrarAdapterProductivo()
    {
        ServiceCollection servicios = new();
        ContextoMensajeriaBuilder builder = new(servicios);

        builder.UsarEjecutorLineaComando();

        ServiceDescriptor descriptor = Assert.Single(
            servicios,
            descriptorActual => descriptorActual.ServiceType == typeof(IEjecutorComandoContextoServicio));
        Assert.Equal(typeof(EjecutorComandoLineaComandoServicio), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
    }

    [Fact]
    public void AgregarMensajeria_PostgreSql_DebeUsarConexionEsquemaYRegistrarInicializador()
    {
        ServiceCollection servicios = new();
        LineaComandoBuilder lineaComandoBuilder = new(servicios);
        lineaComandoBuilder.UsePostgresql(
            "Host=localhost;Database=lineacomando;Username=postgres;Password=123456789",
            "mensajeria_test");

        lineaComandoBuilder.AgregarMensajeria(_ => { });

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        using MensajeriaContextoDB contexto = serviceProvider.GetRequiredService<MensajeriaContextoDB>();
        NpgsqlConnectionStringBuilder builderConexion = new(contexto.Database.GetDbConnection().ConnectionString);

        Assert.Equal("mensajeria_test", builderConexion.SearchPath);
        Assert.Equal("mensajeria_test", contexto.Model.GetDefaultSchema());
        Assert.Single(lineaComandoBuilder.InicializadoresExternos);
    }

    [Fact]
    public void AgregarMensajeria_ConEsquemaPropio_DebeUsarloYRegistrarUnSoloContexto()
    {
        ServiceCollection servicios = new();
        LineaComandoBuilder lineaComandoBuilder = new(servicios);
        lineaComandoBuilder.UsePostgresql(
            "Host=localhost;Database=lineacomando;Username=postgres;Password=123456789;Application Name=linea_comando",
            "mensajeria_linea_comando");

        lineaComandoBuilder.AgregarMensajeria(mensajeria =>
            mensajeria.UsarPostgreSQL(
                "Host=localhost;Database=lineacomando;Username=postgres;Password=123456789;Application Name=mensajeria_propia",
                "msj"));

        Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType == typeof(DbContextOptions<MensajeriaContextoDB>));
        Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType == typeof(MensajeriaContextoDB));
        Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType
                == typeof(IDbContextOptionsConfiguration<MensajeriaContextoDB>));
        Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType == typeof(DbContextOptions));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        using MensajeriaContextoDB contexto =
            serviceProvider.GetRequiredService<MensajeriaContextoDB>();
        NpgsqlConnectionStringBuilder conexion =
            new(contexto.Database.GetDbConnection().ConnectionString);

        Assert.Equal("msj", conexion.SearchPath);
        Assert.Equal("mensajeria_propia", conexion.ApplicationName);
        Assert.Equal("msj", contexto.Model.GetDefaultSchema());
    }

    [Fact]
    public void UsarPostgreSQL_DosVeces_DebeQuedarSoloLaUltima()
    {
        ServiceCollection servicios = new();
        servicios.AgregarMensajeria(mensajeria =>
        {
            mensajeria.UsarPostgreSQL(
                "Host=localhost;Database=primera;Username=postgres;Password=123456789;Application Name=primera",
                "esquema_primero");
            mensajeria.UsarPostgreSQL(
                "Host=localhost;Database=segunda;Username=postgres;Password=123456789;Application Name=segunda",
                "esquema_segundo");
        });

        Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType == typeof(DbContextOptions<MensajeriaContextoDB>));
        Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType == typeof(MensajeriaContextoDB));
        Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType
                == typeof(IDbContextOptionsConfiguration<MensajeriaContextoDB>));
        Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType == typeof(DbContextOptions));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        using MensajeriaContextoDB contexto =
            serviceProvider.GetRequiredService<MensajeriaContextoDB>();
        NpgsqlConnectionStringBuilder conexion =
            new(contexto.Database.GetDbConnection().ConnectionString);

        Assert.Equal("segunda", conexion.Database);
        Assert.Equal("segunda", conexion.ApplicationName);
        Assert.Equal("esquema_segundo", conexion.SearchPath);
        Assert.Equal("esquema_segundo", contexto.Model.GetDefaultSchema());
    }

    [Fact]
    public void AgregarMensajeria_MotorDistintoAlDeLineaComando_DebeFallar()
    {
        ServiceCollection servicios = new();
        LineaComandoBuilder lineaComandoBuilder = new(servicios);
        lineaComandoBuilder.UsePostgresql(
            "Host=localhost;Database=lineacomando;Username=postgres;Password=123456789",
            "linea_comando");

        InvalidOperationException excepcion = Assert.Throws<InvalidOperationException>(() =>
            lineaComandoBuilder.AgregarMensajeria(mensajeria =>
                mensajeria.UsarSqlServer(
                    "Server=localhost;Database=lineacomando;User Id=sa;Password=ClaveTemporal123;TrustServerCertificate=True",
                    "mensajeria_sql")));

        Assert.Contains("mismo motor", excepcion.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AgregarMensajeria_SqlServer_DebeUsarConexionEsquemaYRegistrarInicializador()
    {
        ServiceCollection servicios = new();
        LineaComandoBuilder lineaComandoBuilder = new(servicios);
        lineaComandoBuilder.UseSqlServer(
            "Server=localhost;Database=lineacomando;User Id=sa;Password=ClaveTemporal123;TrustServerCertificate=True",
            "mensajeria_sql");

        lineaComandoBuilder.AgregarMensajeria(_ => { });

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        using MensajeriaContextoDB contexto = serviceProvider.GetRequiredService<MensajeriaContextoDB>();

        Assert.Contains("SqlServer", contexto.Database.ProviderName, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("mensajeria_sql", contexto.Model.GetDefaultSchema());
        Assert.Single(lineaComandoBuilder.InicializadoresExternos);
    }

    [Fact]
    public void AgregarMensajeria_Sqlite_DebeRechazarMotorNoSoportado()
    {
        ServiceCollection servicios = new();
        LineaComandoBuilder lineaComandoBuilder = new(servicios);
        lineaComandoBuilder.UseSqlite("Data Source=:memory:");

        Assert.Throws<NotSupportedException>(() => lineaComandoBuilder.AgregarMensajeria(_ => { }));
    }

    [Fact]
    public async Task InicializarLineaComandoAsync_DebeEjecutarInicializadoresExternosAntesDeConfiguracionComandos()
    {
        ServiceCollection servicios = new();
        List<string> ejecuciones = [];
        LineaComandoBuilder lineaComandoBuilder = new(servicios);
        servicios.AddLineaComando("prueba", (_, _, _) =>
        {
            ejecuciones.Add("configuracion");
            return Task.CompletedTask;
        });

        lineaComandoBuilder.AgregarInicializadorExterno((_, _, _) =>
        {
            ejecuciones.Add("externo");
            return Task.CompletedTask;
        });

        servicios.AddSingleton(lineaComandoBuilder);
        servicios.AddSingleton<FactoriaAbstractaComandos<string, ResultadoComando>>();
        servicios.AddSingleton<IFactoriaAbstractaComandos<string, ResultadoComando>>(
            provider => provider.GetRequiredService<FactoriaAbstractaComandos<string, ResultadoComando>>());
        servicios.AddSingleton<IRegistroComandos<string, ResultadoComando>>(new RegistroComandosFake(ejecuciones));

        using ServiceProvider serviceProvider = servicios.BuildServiceProvider();

        await serviceProvider.InicializarLineaComandoAsync();

        Assert.Equal(["externo", "configuracion", "factoria"], ejecuciones);
    }

    [Fact]
    public void Constructor_DebeRegistrarEstrategiasResultadoComandoBaseSinDuplicados()
    {
        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);

        List<ServiceDescriptor> descriptoresIniciales = servicios
            .Where(descriptor => descriptor.ServiceType == typeof(IEstrategiaResultadoComando))
            .ToList();

        Assert.Equal(2, descriptoresIniciales.Count);
        Assert.Contains(
            descriptoresIniciales,
            descriptor => descriptor.ImplementationType == typeof(EstrategiaResultadoTextoComando));
        Assert.Contains(
            descriptoresIniciales,
            descriptor => descriptor.ImplementationType == typeof(EstrategiaResultadoMultimediaComando));

        builder.AgregarEstrategiaResultadoComando<EstrategiaResultadoTextoComando>();

        List<ServiceDescriptor> descriptoresTrasDuplicado = servicios
            .Where(descriptor => descriptor.ServiceType == typeof(IEstrategiaResultadoComando))
            .ToList();

        Assert.Equal(2, descriptoresTrasDuplicado.Count);

        using ServiceProvider proveedor = servicios.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true
            });
        using IServiceScope alcance = proveedor.CreateScope();
        List<IEstrategiaResultadoComando> estrategias = alcance.ServiceProvider
            .GetServices<IEstrategiaResultadoComando>()
            .ToList();

        Assert.Equal(2, estrategias.Count);
        Assert.Contains(estrategias, estrategia => estrategia is EstrategiaResultadoTextoComando);
        Assert.Contains(estrategias, estrategia => estrategia is EstrategiaResultadoMultimediaComando);
    }

    [Fact]
    public void AgregarEstrategiaResultadoComando_DebeRegistrarEstrategiaPersonalizadaSinDuplicar()
    {
        ServiceCollection servicios = new();
        MensajeriaBuilder builder = new(servicios);

        builder.AgregarEstrategiaResultadoComando<EstrategiaResultadoComandoPrueba>();
        builder.AgregarEstrategiaResultadoComando<EstrategiaResultadoComandoPrueba>();

        ServiceDescriptor descriptorPersonalizado = Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType == typeof(IEstrategiaResultadoComando)
                && descriptor.ImplementationType == typeof(EstrategiaResultadoComandoPrueba));
        Assert.Equal(typeof(EstrategiaResultadoComandoPrueba), descriptorPersonalizado.ImplementationType);

        using ServiceProvider proveedor = servicios.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true
            });
        using IServiceScope alcance = proveedor.CreateScope();
        List<IEstrategiaResultadoComando> estrategias = alcance.ServiceProvider
            .GetServices<IEstrategiaResultadoComando>()
            .ToList();

        Assert.Equal(3, estrategias.Count);
        Assert.Contains(estrategias, estrategia => estrategia is EstrategiaResultadoTextoComando);
        Assert.Contains(estrategias, estrategia => estrategia is EstrategiaResultadoMultimediaComando);
        Assert.Contains(estrategias, estrategia => estrategia is EstrategiaResultadoComandoPrueba);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(1_500_000)]
    public void UsarIntencionOpenRouter_LimiteTokensCompactacionInvalido_DebeLanzarArgumentOutOfRange(
        int limiteTokensCompactacion)
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            builder.UsarIntencionOpenRouter(
                "api-key-prueba",
                openRouter => openRouter.UsarMiniMax(
                    PromptAgentePrueba,
                    configuracion =>
                        configuracion.LimiteTokensCompactacion = limiteTokensCompactacion)));

        ServiceCollection serviciosConLimiteExplicito = new();
        serviciosConLimiteExplicito.AddLogging();
        ContextoMensajeriaBuilder builderConLimiteExplicito = new(
            serviciosConLimiteExplicito);
        builderConLimiteExplicito.UsarIntencionOpenRouter(
            "api-key-prueba",
            openRouter => openRouter.UsarMiniMax(
                PromptAgentePrueba,
                configuracion => configuracion.LimiteTokensCompactacion = 120_000));
        using ServiceProvider proveedorExplicito =
            serviciosConLimiteExplicito.BuildServiceProvider();
        ConfiguracionMiniMaxOpenRouter configuracionExplicita =
            proveedorExplicito.GetRequiredService<ConfiguracionMiniMaxOpenRouter>();

        Assert.Equal(
            120_000,
            configuracionExplicita.ObtenerUmbralCompactacionTokens());

        ServiceCollection serviciosPorDefecto = new();
        serviciosPorDefecto.AddLogging();
        ContextoMensajeriaBuilder builderPorDefecto = new(serviciosPorDefecto);
        builderPorDefecto.UsarIntencionOpenRouter(
            "api-key-prueba",
            openRouter => openRouter.UsarMiniMax(PromptAgentePrueba));
        using ServiceProvider proveedorPorDefecto =
            serviciosPorDefecto.BuildServiceProvider();
        ConfiguracionMiniMaxOpenRouter configuracionPorDefecto =
            proveedorPorDefecto.GetRequiredService<ConfiguracionMiniMaxOpenRouter>();

        Assert.Equal(
            800_000,
            configuracionPorDefecto.ObtenerUmbralCompactacionTokens());
    }

    [Fact]
    public void UsarIntencionOpenCode_LimitesVentanaInvalidos_DebeLanzarArgumentOutOfRange()
    {
        (int? LimiteVentana, int? LimiteCompactacion)[] casos =
        [
            (0, null),
            (-5, null),
            (null, 0),
            (null, -1),
            (100_000, 150_000)
        ];

        foreach ((int? limiteVentana, int? limiteCompactacion) in casos)
        {
            ServiceCollection servicios = new();
            servicios.AddLogging();
            ContextoMensajeriaBuilder builder = new(servicios);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                builder.UsarIntencionOpenCode(
                    PromptAgentePrueba,
                    "mensajeria-contexto",
                    configuracion =>
                    {
                        configuracion.Servidor =
                            new Uri("http://opencode:4096");
                        configuracion.AutenticacionBasica =
                            new ConfiguracionAutenticacionBasicaOpenCode(
                                "opencode",
                                "clave-secreta");
                        configuracion.LimiteVentanaTokens = limiteVentana;
                        configuracion.LimiteTokensCompactacion =
                            limiteCompactacion;
                    }));
        }
    }

    [Fact]
    public void UsarIntencionOpenCode_DebeRegistrarCacheVentanaAgenteComoSingleton()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);

        ConfigurarOpenCode(builder);

        ServiceDescriptor descriptor = ObtenerDescriptor(
            servicios,
            typeof(ICacheVentanaAgenteOpenCode));

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Equal(
            typeof(CacheVentanaAgenteOpenCode),
            descriptor.ImplementationType);
    }

    private sealed class RegistroComandosFake : IRegistroComandos<string, ResultadoComando>
    {
        private readonly IList<string> ejecuciones;

        public RegistroComandosFake(IList<string> ejecuciones)
        {
            this.ejecuciones = ejecuciones;
        }

        public IDictionary<string, MetadatosComando> ComandosRegistrados { get; } = new Dictionary<string, MetadatosComando>();

        public Task<IEnumerable<MetadatosComando>> ObtenerComandosRegistradosAsync(CancellationToken token = default)
        {
            return Task.FromResult<IEnumerable<MetadatosComando>>([]);
        }

        public Task ConstruirFactoriaAsync(
            IFactoriaAbstractaComandos<string, ResultadoComando> factoria,
            CancellationToken token = default)
        {
            ejecuciones.Add("factoria");
            return Task.CompletedTask;
        }

        public Task RegistrarComandoAsync(MetadatosComando metadatos, IComandoCreador<string, ResultadoComando> comandoCreador, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        public Task EliminarRegistroComandoAsync(string rutaComando, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }
    }

    private static ServiceDescriptor ObtenerDescriptor(
        IServiceCollection servicios,
        Type tipoServicio)
    {
        return Assert.Single(
            servicios,
            descriptor => descriptor.ServiceType == tipoServicio);
    }

    private static void ConfigurarOpenCode(
        ContextoMensajeriaBuilder builder)
    {
        builder.UsarIntencionOpenCode(
            PromptAgentePrueba,
            "mensajeria-contexto",
            configuracion =>
            {
                configuracion.Servidor =
                    new Uri("http://opencode:4096");
                configuracion.AutenticacionBasica =
                    new ConfiguracionAutenticacionBasicaOpenCode(
                        "opencode",
                        "clave-secreta");
            });
    }

    private static HttpClient ObtenerHttpClient(
        OpenCodeCliente cliente)
    {
        FieldInfo campo = typeof(OpenCodeCliente).GetField(
            "httpClient",
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException(
                "No se encontro el HttpClient tipado de OpenCode.");
        return (HttpClient)campo.GetValue(cliente)!;
    }

    private sealed class IntencionPersonalizadaPrueba : IIntencionContextoConversacionServicio
    {
        public Task<ResultadoIntencionContexto> DecidirAsync(
            SolicitudIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<ResultadoCompactacionIntencionContexto> CompactarAsync(
            SolicitudCompactacionIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class EstrategiaTipoNuevoPrueba : IEstrategiaConversionMensajeInfobip
    {
        public IReadOnlyCollection<string> TiposInfobip { get; } = ["NEW_TYPE"];

        public ResultadoConversionMensajeEntranteInfobip Convertir(
            WebhookReceiptInfobip recepcion)
        {
            return ResultadoConversionMensajeEntranteInfobip.Exito(
                new DTORegistrarMensajeEntranteSolicitud
                {
                    Mensaje = new DTOMensajeEntrante { TipoMensaje = "pedido" }
                });
        }
    }

    private sealed class ComunicacionMensajeriaPrueba : IComunicacionMensajeriaAPI
    {
        public Task<DTORegistrarMensajeEntranteSolicitud> EsperarMensajeEntranteAsync(
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<DTOResultadoEnvioMensaje> EnviarMensajeAsync(
            DTOEnvioMensajePendiente mensaje,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class PasarelaPrueba : IPasarelaNotificacionAdministrador
    {
        public Task EnviarAsync(
            NotificacionAdministrador notificacion,
            CancellationToken ct)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class ResultadoPersonalizadoPrueba : IResultadoComandoContexto
    {
    }

    private sealed class EstrategiaResultadoComandoPrueba : IEstrategiaResultadoComando
    {
        public Type TipoResultado => typeof(ResultadoPersonalizadoPrueba);

        public Resultado<PlanProcesamientoResultadoComando> Procesar(IResultadoComandoContexto resultado)
        {
            return Resultado<PlanProcesamientoResultadoComando>.Exito(
                new PlanProcesamientoResultadoComando
                {
                    ContenidoParaIA = "resultado-personalizado"
                });
        }
    }
}
