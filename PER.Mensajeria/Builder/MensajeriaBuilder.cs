using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;
using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.API.Canal;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.CargarEventosMensajeriaPendientes;
using PER.Mensajeria.Aplicacion.CargarEventosMensajeriaSalidaPendientes;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Entrada;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Salida;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Aplicacion.Contexto.Renderizado;
using PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;
using PER.Mensajeria.Aplicacion.Contexto.VerArchivoContexto;
using PER.Mensajeria.Aplicacion.EnvioMultimedia;
using PER.Mensajeria.Aplicacion.EnvioVentana;
using PER.Mensajeria.Aplicacion.Infobip.CargarPendientes;
using PER.Mensajeria.Aplicacion.Infobip.Cola;
using PER.Mensajeria.Aplicacion.Infobip.ConfirmarMensajeEntrante;
using PER.Mensajeria.Aplicacion.Infobip.Envio;
using PER.Mensajeria.Aplicacion.Infobip.InformeEntrega;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;
using PER.Mensajeria.Aplicacion.Infobip.ObtenerMensajeEntrante;
using PER.Mensajeria.Aplicacion.Infobip.RegistrarWebhook;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Aplicacion.ObtenerMensajeSalidaPendiente;
using PER.Mensajeria.Aplicacion.OrquestarMensajeContexto;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;
using PER.Mensajeria.Aplicacion.RegistrarResultadoEnvioMensaje;
using PER.Mensajeria.Aplicacion.RenovarLineaContexto;
using PER.Mensajeria.Aplicacion.VentanaConversacion;
using PER.Mensajeria.Builder.Persistencia;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Esquema;
using PER.Mensajeria.Datos.Infobip.Esquema;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Servicio.Infobip;
using PER.Mensajeria.Servicio.Mensaje;
using PER.Mensajeria.Servicio.Orquestador;

namespace PER.Mensajeria.Builder;

public class MensajeriaBuilder : IMensajeriaBuilder
{
    private readonly IServiceCollection servicios;
    private readonly List<ServiceDescriptor> descriptoresOpcionesDbContext = [];
    private readonly RegistroProveedoresUrlMultimedia registroProveedoresUrlMultimedia = new();

    public MensajeriaBuilder(IServiceCollection servicios)
    {
        this.servicios = servicios;
        RegistrarServiciosBase();
    }

    internal bool BaseDatosConfigurada { get; private set; }

    internal ProveedorBaseDatosMensajeria ProveedorBaseDatos { get; private set; } =
        ProveedorBaseDatosMensajeria.NoConfigurado;

    public IMensajeriaBuilder UsarPostgreSQL(string cadenaConexion)
    {
        return UsarPostgreSQL(cadenaConexion, null);
    }

    public IMensajeriaBuilder UsarPostgreSQL(string cadenaConexion, string? esquema)
    {
        string cadenaConexionFinal = ConstruirCadenaConexionPostgreSql(cadenaConexion, esquema);
        ReemplazarSingleton(new ConfiguracionMensajeriaContextoDB { Esquema = esquema });
        ReemplazarSingleton(new ConfiguracionInicializacionEsquemaMensajeria
        {
            Proveedor = ProveedorBaseDatosMensajeria.PostgreSql,
            CadenaConexion = cadenaConexion,
            Esquema = esquema
        });
        RegistrarContexto(opciones =>
        {
            opciones.UseNpgsql(cadenaConexionFinal);
            opciones.ReplaceService<IModelCacheKeyFactory, ModeloCachePorEsquema>();
        });
        BaseDatosConfigurada = true;
        ProveedorBaseDatos = ProveedorBaseDatosMensajeria.PostgreSql;
        return this;
    }

    public IMensajeriaBuilder UsarSqlServer(string cadenaConexion)
    {
        return UsarSqlServer(cadenaConexion, null);
    }

    public IMensajeriaBuilder UsarSqlServer(string cadenaConexion, string? esquema)
    {
        ReemplazarSingleton(new ConfiguracionMensajeriaContextoDB { Esquema = esquema });
        ReemplazarSingleton(new ConfiguracionInicializacionEsquemaMensajeria
        {
            Proveedor = ProveedorBaseDatosMensajeria.SqlServer,
            CadenaConexion = cadenaConexion,
            Esquema = esquema
        });
        RegistrarContexto(opciones =>
        {
            opciones.UseSqlServer(cadenaConexion);
            opciones.ReplaceService<IModelCacheKeyFactory, ModeloCachePorEsquema>();
        });
        BaseDatosConfigurada = true;
        ProveedorBaseDatos = ProveedorBaseDatosMensajeria.SqlServer;
        return this;
    }

    public IMensajeriaBuilder ConfigurarLineaConversacion(TimeSpan tiempoMaximoInactividad)
    {
        ReemplazarSingleton(new ConfiguracionLineaConversacion
        {
            TiempoMaximoInactividad = tiempoMaximoInactividad
        });

        return this;
    }

    public IMensajeriaBuilder ConfigurarContexto(Action<IContextoMensajeriaBuilder> configurarContexto)
    {
        ContextoMensajeriaBuilder contextoBuilder = new(servicios);
        configurarContexto(contextoBuilder);
        return this;
    }

    public IMensajeriaBuilder ConfigurarContextoConversacion(ConfiguracionContextoConversacion configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();
        ReemplazarSingleton(configuracion);
        return this;
    }

    public IMensajeriaBuilder ConfigurarOrquestadorContexto(ConfiguracionOrquestadorContexto configuracion)
    {
        ReemplazarSingleton(configuracion);
        return this;
    }

    public IMensajeriaBuilder ConfigurarAgrupacionMensajesEntrada(
        ConfiguracionAgrupacionMensajesEntrada configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();
        ReemplazarSingleton(configuracion);
        return this;
    }

    public IMensajeriaBuilder ConfigurarTiposMensajeEntrada(IConfiguration seccion)
    {
        ArgumentNullException.ThrowIfNull(seccion);

        ConfiguracionTiposMensajeEntrada configuracion = new();

        foreach (IConfigurationSection hijo in seccion
            .GetSection("Desactivados")
            .GetChildren())
        {
            if (!string.IsNullOrWhiteSpace(hijo.Value))
            {
                configuracion.Desactivados.Add(hijo.Value);
            }
        }

        string? orquestarReacciones = seccion["OrquestarReacciones"];
        if (!string.IsNullOrWhiteSpace(orquestarReacciones))
        {
            if (!bool.TryParse(orquestarReacciones, out bool valor))
            {
                throw new ArgumentException(
                    $"El valor '{orquestarReacciones}' de 'OrquestarReacciones' no es "
                    + "un booleano valido.",
                    nameof(seccion));
            }

            configuracion.OrquestarReacciones = valor;
        }

        return ConfigurarTiposMensajeEntrada(configuracion);
    }

    public IMensajeriaBuilder ConfigurarTiposMensajeEntrada(
        ConfiguracionTiposMensajeEntrada configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();
        ReemplazarSingleton(configuracion);
        return this;
    }

    public IMensajeriaBuilder ConfigurarTiposMensajeSalida(IConfiguration seccion)
    {
        ArgumentNullException.ThrowIfNull(seccion);

        ConfiguracionTiposMensajeSalida configuracion = new();

        foreach (IConfigurationSection hijo in seccion
            .GetSection("Desactivados")
            .GetChildren())
        {
            if (!string.IsNullOrWhiteSpace(hijo.Value))
            {
                configuracion.Desactivados.Add(hijo.Value);
            }
        }

        return ConfigurarTiposMensajeSalida(configuracion);
    }

    public IMensajeriaBuilder ConfigurarTiposMensajeSalida(
        ConfiguracionTiposMensajeSalida configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.ValidarValores();
        ReemplazarSingleton(configuracion);
        return this;
    }

    public IMensajeriaBuilder AgregarWorkerOrquestador()
    {
        AgregarHostedServiceSiNoExiste<OrquestadorContextoWorker>();
        AgregarHostedServiceSiNoExiste<NotificacionAdministradorWorker>();
        return this;
    }

    public IMensajeriaBuilder AgregarPasarelaNotificacionAdministrador<TPasarela>()
        where TPasarela : class, IPasarelaNotificacionAdministrador
    {
        RemoverServicios<IPasarelaNotificacionAdministrador>();
        servicios.AddSingleton<IPasarelaNotificacionAdministrador, TPasarela>();
        return this;
    }

    public IMensajeriaBuilder ConfigurarNotificacionAdministrador(
        ConfiguracionNotificacionAdministrador configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();
        ReemplazarSingleton(configuracion);
        return this;
    }

    public IMensajeriaBuilder ConfigurarPlantillaFueraDeVentana(
        ConfiguracionPlantillaFueraDeVentana configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();
        ReemplazarSingleton(configuracion);
        return this;
    }

    public IMensajeriaBuilder ConfigurarPreparacionArchivos(
        ConfiguracionPreparacionArchivos configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();
        ReemplazarSingleton(configuracion);
        return this;
    }

    public IMensajeriaBuilder ConfigurarMultimediaComando(
        ConfiguracionMultimediaComando configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();
        ReemplazarSingleton(configuracion);
        return this;
    }

    public IMensajeriaBuilder ConfigurarMultimediaComando(IConfiguration seccion)
    {
        ArgumentNullException.ThrowIfNull(seccion);

        if (string.IsNullOrWhiteSpace(
                seccion[nameof(ConfiguracionMultimediaComando.MaximoElementosPorResultado)]))
        {
            IConfigurationSection seccionAnidada = seccion.GetSection("Mensajeria:MultimediaComando");
            if (seccionAnidada.Exists())
            {
                seccion = seccionAnidada;
            }
        }

        ConfiguracionMultimediaComando configuracion = new();
        configuracion.MaximoElementosPorResultado = LeerEnteroDeSeccion(
            seccion,
            nameof(ConfiguracionMultimediaComando.MaximoElementosPorResultado),
            configuracion.MaximoElementosPorResultado);
        configuracion.MaximoMediosPorRespuesta = LeerEnteroDeSeccion(
            seccion,
            nameof(ConfiguracionMultimediaComando.MaximoMediosPorRespuesta),
            configuracion.MaximoMediosPorRespuesta);
        configuracion.VerificarUrlAntesDeEnviar = LeerBooleanoDeSeccion(
            seccion,
            nameof(ConfiguracionMultimediaComando.VerificarUrlAntesDeEnviar),
            configuracion.VerificarUrlAntesDeEnviar);

        return ConfigurarMultimediaComando(configuracion);
    }

    public IMensajeriaBuilder AgregarProveedorUrlMultimedia<T>(
        string nombre,
        bool predeterminado = false)
        where T : class, IProveedorUrlMultimedia
    {
        RegistrarNombreProveedorUrlMultimedia(nombre, predeterminado);
        servicios.AddKeyedScoped<IProveedorUrlMultimedia, T>(nombre);
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaMultimediaMensajeSaliente>();
        return this;
    }

    public IMensajeriaBuilder AgregarProveedorUrlMultimedia(
        string nombre,
        Func<IServiceProvider, IProveedorUrlMultimedia> factoria,
        bool predeterminado = false)
    {
        ArgumentNullException.ThrowIfNull(factoria);

        RegistrarNombreProveedorUrlMultimedia(nombre, predeterminado);
        servicios.AddKeyedScoped<IProveedorUrlMultimedia>(
            nombre,
            (proveedor, _) => factoria(proveedor));
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaMultimediaMensajeSaliente>();
        return this;
    }

    public IMensajeriaBuilder AgregarEstrategiaResultadoComando<TImplementacion>()
        where TImplementacion : class, IEstrategiaResultadoComando
    {
        servicios.TryAddEnumerable(
            ServiceDescriptor.Scoped<IEstrategiaResultadoComando, TImplementacion>());
        return this;
    }

    private void RegistrarNombreProveedorUrlMultimedia(string nombre, bool predeterminado)
    {
        registroProveedoresUrlMultimedia.Registrar(nombre, predeterminado);
    }

    public IMensajeriaBuilder AgregarAlmacenamientoArchivos<TAlmacenamiento>()
        where TAlmacenamiento : class, IAlmacenamientoArchivosMensajeria
    {
        VerificarAlmacenamientoNoRegistrado();
        servicios.AddSingleton<IAlmacenamientoArchivosMensajeria, TAlmacenamiento>();
        return this;
    }

    public IMensajeriaBuilder AgregarAlmacenamientoArchivosDisco(string rutaBase)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaBase);
        VerificarAlmacenamientoNoRegistrado();
        servicios.AddSingleton<IAlmacenamientoArchivosMensajeria>(
            proveedor => new AlmacenamientoArchivosDisco(
                rutaBase,
                proveedor.GetRequiredService<TimeProvider>()));
        return this;
    }

    public IMensajeriaBuilder AgregarWorkerMensajeria<TComunicacion>()
        where TComunicacion : class, IComunicacionMensajeriaAPI
    {
        if (ExisteServicio<IRecepcionMensajeriaAPI>() || ExisteServicio<IEnvioMensajeriaAPI>())
        {
            if (!ExisteServicio<TComunicacion>())
            {
                throw new InvalidOperationException(
                    "Ya existe otra comunicacion de mensajeria registrada.");
            }

            AgregarHostedServiceSiNoExiste<MensajeriaWorker>();
            return this;
        }

        if (!ExisteServicio<TComunicacion>())
        {
            servicios.AddSingleton<TComunicacion>();
        }

        servicios.AddSingleton<IComunicacionMensajeriaAPI>(
            proveedor => proveedor.GetRequiredService<TComunicacion>());
        servicios.AddSingleton<IRecepcionMensajeriaAPI>(
            proveedor => proveedor.GetRequiredService<TComunicacion>());
        servicios.AddSingleton<IEnvioMensajeriaAPI>(
            proveedor => proveedor.GetRequiredService<TComunicacion>());
        AgregarHostedServiceSiNoExiste<MensajeriaWorker>();
        return this;
    }

    public IMensajeriaBuilder AgregarWorkerMensajeriaEntradaInfobip()
    {
        if (ExisteServicio<IRecepcionMensajeriaAPI>()
            && !ExisteServicio<ComunicacionInfobipServicio>())
        {
            throw new InvalidOperationException(
                "Ya existe otra comunicacion de entrada de mensajeria registrada.");
        }

        AgregarSiNoExisteSingleton<IColaRecepcionesInfobipServicio, ColaRecepcionesInfobipServicio>();
        AgregarSiNoExisteScoped<IMapeadorWebhookInfobipServicio, MapeadorWebhookInfobipServicio>();
        AgregarEstrategiaConversion<ConversionTextoInfobip>();
        AgregarEstrategiaConversion<ConversionUbicacionInfobip>();
        AgregarEstrategiaConversion<ConversionMedioInfobip>();
        AgregarEstrategiaConversion<ConversionContactoInfobip>();
        AgregarEstrategiaConversion<ConversionReaccionInfobip>();
        AgregarEstrategiaConversion<ConversionRespuestaInteractivaInfobip>();
        AgregarEstrategiaConversion<ConversionFormularioInfobip>();
        AgregarEstrategiaConversion<ConversionStickerInfobip>();
        AgregarEstrategiaConversion<ConversionPedidoInfobip>();
        AgregarEstrategiaConversion<ConversionConfirmacionPagoInfobip>();
        AgregarEstrategiaConversion<ConversionPermisoLlamadaInfobip>();
        AgregarEstrategiaConversion<ConversionAutenticacionInfobip>();
        AgregarEstrategiaConversion<ConversionNoSoportadoInfobip>();
        AgregarSiNoExisteScoped<IConvertidorMensajeEntranteInfobipServicio, ConvertidorMensajeEntranteInfobipServicio>();
        AgregarSiNoExisteScoped<IRegistrarWebhookInfobipAplicacion, RegistrarWebhookInfobipAplicacion>();
        AgregarSiNoExisteScoped<IProcesarInformeEntregaInfobipAplicacion, ProcesarInformeEntregaInfobipAplicacion>();
        AgregarSiNoExisteScoped<IObtenerMensajeEntranteInfobipAplicacion, ObtenerMensajeEntranteInfobipAplicacion>();
        AgregarSiNoExisteScoped<IConfirmarMensajeEntranteInfobipAplicacion, ConfirmarMensajeEntranteInfobipAplicacion>();
        AgregarSiNoExisteScoped<ICargarRecepcionesInfobipPendientesAplicacion, CargarRecepcionesInfobipPendientesAplicacion>();
        AgregarSiNoExisteSingleton<ComunicacionInfobipServicio, ComunicacionInfobipServicio>();

        if (!ExisteServicio<IRecepcionMensajeriaAPI>())
        {
            servicios.AddSingleton<IRecepcionMensajeriaAPI>(
                proveedor => proveedor.GetRequiredService<ComunicacionInfobipServicio>());
        }

        if (!ExisteServicio<IConfirmacionMensajeEntranteAPI>())
        {
            servicios.AddSingleton<IConfirmacionMensajeEntranteAPI>(
                proveedor => proveedor.GetRequiredService<ComunicacionInfobipServicio>());
        }

        if (!ExisteServicio<IRecepcionWebhookInfobipAPI>())
        {
            servicios.AddSingleton<IRecepcionWebhookInfobipAPI>(
                proveedor => proveedor.GetRequiredService<ComunicacionInfobipServicio>());
        }

        bool inicializadorRegistrado = servicios.Any(descriptor =>
            descriptor.ServiceType == typeof(IInicializadorModuloEsquemaMensajeria)
            && descriptor.ImplementationType == typeof(InicializadorModuloEsquemaInfobip));
        if (!inicializadorRegistrado)
        {
            servicios.AddSingleton<IInicializadorModuloEsquemaMensajeria,
                InicializadorModuloEsquemaInfobip>();
        }

        AgregarHostedServiceSiNoExiste<MensajeriaWorker>();
        return this;
    }

    public IMensajeriaBuilder AgregarWorkerMensajeriaInfobip(
        Uri servidor,
        string apiKey,
        Action<ConfiguracionClienteInfobip>? configurar = null)
    {
        ArgumentNullException.ThrowIfNull(servidor);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        if (ExisteServicio<IEnvioMensajeriaAPI>()
            && !ExisteServicio<ConfiguracionClienteInfobip>())
        {
            throw new InvalidOperationException(
                "Ya existe otra comunicación de salida de mensajería registrada.");
        }

        ConfiguracionClienteInfobip configuracion = new(servidor, apiKey);
        configurar?.Invoke(configuracion);
        configuracion.Validar();
        AgregarWorkerMensajeriaEntradaInfobip();
        ReemplazarSingleton(configuracion);
        AgregarEstrategiaAdaptacionSalida<EstrategiaAdaptacionTextoInfobip>();
        AgregarEstrategiaAdaptacionSalida<EstrategiaAdaptacionMedioInfobip>();
        AgregarEstrategiaAdaptacionSalida<EstrategiaAdaptacionUbicacionInfobip>();
        AgregarEstrategiaAdaptacionSalida<EstrategiaAdaptacionBotonesInfobip>();
        AgregarEstrategiaAdaptacionSalida<EstrategiaAdaptacionListaInfobip>();
        AgregarEstrategiaAdaptacionSalida<EstrategiaAdaptacionContactoInfobip>();
        AgregarEstrategiaAdaptacionSalida<EstrategiaAdaptacionPlantillaInfobip>();
        AgregarSiNoExisteSingleton<IAdaptadorMensajeSalidaInfobip,
            AdaptadorMensajeSalidaInfobip>();
        AgregarSiNoExisteScoped<IRegistrarIntentoEnvioInfobipAplicacion,
            RegistrarIntentoEnvioInfobipAplicacion>();

        if (!ExisteServicio<IInfobipWhatsAppCliente>())
        {
            servicios
                .AddHttpClient<IInfobipWhatsAppCliente, InfobipWhatsAppCliente>()
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(2)
                })
                .RedactLoggedHeaders(["Authorization"]);
        }

        AgregarObtencionArchivo<ObtencionArchivoInfobip>();

        if (!ExisteServicio<IEnvioMensajeriaAPI>())
        {
            servicios.AddSingleton<IEnvioMensajeriaAPI>(
                proveedor => proveedor.GetRequiredService<ComunicacionInfobipServicio>());
        }

        AgregarHostedServiceSiNoExiste<MensajeriaWorker>();
        return this;
    }

    private void RegistrarServiciosBase()
    {
        servicios.AddLogging();
        AgregarSiNoExisteSingleton<IColaEventosMensajeriaEntradaServicio, ColaEventosMensajeriaEntradaServicio>();
        AgregarSiNoExisteSingleton<IColaEventosMensajeriaSalidaServicio, ColaEventosMensajeriaSalidaServicio>();
        AgregarSiNoExisteScoped<IUnitOfWork, UnitOfWork>();
        AgregarSiNoExisteSingleton<IUnitOfWorkFactory, UnitOfWorkFactory>();
        AgregarSiNoExisteScoped<ICargarEventosMensajeriaPendientesAplicacion, CargarEventosMensajeriaPendientesAplicacion>();
        AgregarSiNoExisteScoped<ICargarEventosMensajeriaSalidaPendientesAplicacion, CargarEventosMensajeriaSalidaPendientesAplicacion>();
        AgregarSiNoExisteScoped<IRegistrarMensajeEntranteAplicacion, RegistrarMensajeEntranteAplicacion>();
        AgregarSiNoExisteSingleton<IReglaProcesamientoMensajeEntrante, ReglaProcesamientoMensajeEntrante>();
        AgregarSiNoExisteScoped<IRegistrarMensajeSalidaAplicacion, RegistrarMensajeSalidaAplicacion>();
        AgregarSiNoExisteScoped<IObtenerMensajeSalidaPendienteAplicacion, ObtenerMensajeSalidaPendienteAplicacion>();
        AgregarSiNoExisteScoped<IRegistrarResultadoEnvioMensajeAplicacion, RegistrarResultadoEnvioMensajeAplicacion>();
        AgregarSiNoExisteScoped<IRegistrarFalloEnvioMultimediaAplicacion, RegistrarFalloEnvioMultimediaAplicacion>();
        AgregarSiNoExisteScoped<IRegistrarEnvioBloqueadoVentanaAplicacion, RegistrarEnvioBloqueadoVentanaAplicacion>();
        AgregarSiNoExisteSingleton<IRegistroPlantillaFueraDeVentanaServicio, RegistroPlantillaFueraDeVentanaServicio>();
        AgregarSiNoExisteSingleton(new ConfiguracionPlantillaFueraDeVentana());
        AgregarSiNoExisteScoped<IPlantillaFueraDeVentanaAplicacion, PlantillaFueraDeVentanaAplicacion>();
        if (!ExisteServicio<IVentanaConversacion>())
        {
            servicios.AddScoped<IVentanaConversacion>(proveedor => new VentanaConversacion(
                proveedor.GetRequiredService<IUnitOfWork>(),
                proveedor.GetRequiredService<TimeProvider>()));
        }

        AgregarSiNoExisteSingleton<IPreparadorUrlMultimediaEnvio, PreparadorUrlMultimediaEnvio>();
        servicios.AddHttpClient(
                PreparadorUrlMultimediaEnvio.NombreClienteHttp,
                cliente => cliente.Timeout = PreparadorUrlMultimediaEnvio.TiempoMaximoVerificacion)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2)
            });
        AgregarSiNoExisteScoped<IOrquestarMensajeContextoAplicacion, OrquestarMensajeContextoAplicacion>();
        AgregarSiNoExisteScoped<IPrepararArchivosMensajeAplicacion, PrepararArchivosMensajeAplicacion>();
        AgregarSiNoExisteScoped<IRegistrarContextoIAAplicacion, RegistrarContextoIAAplicacion>();
        AgregarSiNoExisteScoped<IVerArchivoContextoAplicacion, VerArchivoContextoAplicacion>();
        AgregarSiNoExisteScoped<IConsultaMensajesLineaConversacionAnteriorAplicacion, ConsultaMensajesLineaConversacionAnteriorAplicacion>();
        AgregarSiNoExisteScoped<IEjecucionComandoContextoAplicacion, EjecucionComandoContextoAplicacion>();
        AgregarEstrategiaResultadoComando<EstrategiaResultadoTextoComando>();
        AgregarEstrategiaResultadoComando<EstrategiaResultadoMultimediaComando>();
        AgregarSiNoExisteScoped<ICompactacionContextoConversacionAplicacion, CompactacionContextoConversacionAplicacion>();
        AgregarSiNoExisteScoped<IRenovarLineaContextoAplicacion, RenovarLineaContextoAplicacion>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoContenidoMensajeContexto>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoMediosMensajeContexto>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoStickerMensajeContexto>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoContactoMensajeContexto>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoReaccionMensajeContexto>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoRespuestaInteractivaMensajeContexto>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoFormularioMensajeContexto>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoPedidoMensajeContexto>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoConfirmacionPagoMensajeContexto>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoPermisoLlamadaMensajeContexto>();
        AgregarEstrategiaRenderizado<EstrategiaRenderizadoAutenticacionMensajeContexto>();
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaTextoMensajeSaliente>();
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaUbicacionMensajeSaliente>();
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaBotonesMensajeSaliente>();
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaListaMensajeSaliente>();
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaContactoMensajeSaliente>();
        AgregarSiNoExisteScoped<ILectorMensajesSalientes, LectorMensajesSalientes>();
        AgregarSiNoExisteScoped<IRenderizadorMensajeContexto, RenderizadorMensajeContexto>();
        AgregarSiNoExisteSingleton<IMensajeServicio, MensajeServicio>();
        AgregarSiNoExisteSingleton<IOrquestadorContextoServicio, OrquestadorContextoServicio>();
        AgregarSiNoExisteScoped<IContextoConversacionServicio, ContextoConversacionServicio>();
        AgregarSiNoExisteScoped<IValidadorSalidasContexto, ValidadorSalidasContexto>();
        AgregarSiNoExisteScoped<IRegistroNotificacionAdministrador, RegistroNotificacionAdministrador>();
        AgregarSiNoExisteSingleton<IPasarelaNotificacionAdministrador, PasarelaNotificacionAdministradorLog>();
        AgregarSiNoExisteSingleton<TimeProvider>(TimeProvider.System);
        AgregarSiNoExisteSingleton<IInicializadorEsquemaMensajeria,
            InicializadorEsquemaMensajeriaCompuesto>();

        AgregarSiNoExisteSingleton(new ConfiguracionMensajeriaContextoDB());
        AgregarSiNoExisteSingleton(new ConfiguracionInicializacionEsquemaMensajeria());

        AgregarSiNoExisteSingleton(new ConfiguracionLineaConversacion
        {
            TiempoMaximoInactividad = TimeSpan.FromHours(24)
        });

        AgregarSiNoExisteSingleton(new ConfiguracionContextoConversacion());
        AgregarSiNoExisteSingleton(new ConfiguracionOrquestadorContexto());
        AgregarSiNoExisteSingleton(new ConfiguracionAgrupacionMensajesEntrada());
        AgregarSiNoExisteSingleton(new ConfiguracionTiposMensajeEntrada());
        AgregarSiNoExisteSingleton(new ConfiguracionTiposMensajeSalida());
        AgregarSiNoExisteSingleton(new ConfiguracionNotificacionAdministrador());
        AgregarSiNoExisteSingleton(new ConfiguracionPreparacionArchivos());
        AgregarSiNoExisteSingleton(new ConfiguracionMultimediaComando());
        AgregarSiNoExisteSingleton<IRegistroProveedoresUrlMultimedia>(
            registroProveedoresUrlMultimedia);
        AgregarSiNoExisteSingleton<ICapacidadesModeloIA, CapacidadesModeloIA>();
    }

    private static int LeerEnteroDeSeccion(
        IConfiguration seccion,
        string clave,
        int valorPredeterminado)
    {
        string? valor = seccion[clave];
        if (string.IsNullOrWhiteSpace(valor))
        {
            return valorPredeterminado;
        }

        if (!int.TryParse(
                valor,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int leido))
        {
            throw new ArgumentException(
                $"El valor '{valor}' de '{clave}' no es un entero valido.",
                nameof(seccion));
        }

        return leido;
    }

    private static bool LeerBooleanoDeSeccion(
        IConfiguration seccion,
        string clave,
        bool valorPredeterminado)
    {
        string? valor = seccion[clave];
        if (string.IsNullOrWhiteSpace(valor))
        {
            return valorPredeterminado;
        }

        if (!bool.TryParse(valor, out bool leido))
        {
            throw new ArgumentException(
                $"El valor '{valor}' de '{clave}' no es un booleano valido.",
                nameof(seccion));
        }

        return leido;
    }

    private void AgregarObtencionArchivo<TImplementacion>()
        where TImplementacion : class, IObtencionArchivoCanal
    {
        if (ExisteServicio<TImplementacion>())
        {
            return;
        }

        servicios
            .AddHttpClient<TImplementacion>()
            .ConfigurePrimaryHttpMessageHandler(proveedor =>
            {
                string? hostConfigurado = proveedor
                    .GetService<ConfiguracionClienteInfobip>()
                    ?.Servidor.DnsSafeHost;

                return new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                    ConnectCallback = (contexto, cancellationToken) =>
                        ConectarValidandoIpPublicaAsync(contexto, hostConfigurado, cancellationToken)
                };
            })
            .AddHttpMessageHandler(() => new ManejadorErrorValidacionConexionHttp())
            .RedactLoggedHeaders(["Authorization"]);
        servicios.AddTransient<IObtencionArchivoCanal>(
            proveedor => proveedor.GetRequiredService<TImplementacion>());
    }

    private static async ValueTask<Stream> ConectarValidandoIpPublicaAsync(
        SocketsHttpConnectionContext contexto,
        string? hostConfigurado,
        CancellationToken cancellationToken)
    {
        string host = contexto.DnsEndPoint.Host.Trim().TrimEnd('.');
        bool esHostConfigurado = !string.IsNullOrWhiteSpace(hostConfigurado)
            && string.Equals(
                host,
                hostConfigurado.Trim().TrimEnd('.'),
                StringComparison.OrdinalIgnoreCase);

        if (!esHostConfigurado && ObtencionArchivoInfobip.EsHostnameInterno(host))
        {
            throw new InvalidOperationException(
                $"El host destino '{host}' no esta permitido.");
        }

        IPAddress[] direcciones;
        if (IPAddress.TryParse(host, out IPAddress? ipLiteral))
        {
            direcciones = [ipLiteral];
        }
        else
        {
            direcciones = await Dns.GetHostAddressesAsync(
                contexto.DnsEndPoint.Host,
                cancellationToken);
        }

        if (direcciones.Length == 0)
        {
            throw new InvalidOperationException(
                $"El host destino '{host}' no resolvio a ninguna direccion IP.");
        }

        if (!esHostConfigurado)
        {
            foreach (IPAddress direccion in direcciones)
            {
                if (!ObtencionArchivoInfobip.EsIpPublica(direccion))
                {
                    throw new InvalidOperationException(
                        $"La direccion IP '{direccion}' del host destino '{host}' no es publica.");
                }
            }
        }

        Socket socket = new(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(
                direcciones,
                contexto.DnsEndPoint.Port,
                cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private void VerificarAlmacenamientoNoRegistrado()
    {
        if (ExisteServicio<IAlmacenamientoArchivosMensajeria>())
        {
            throw new InvalidOperationException(
                "Solo se puede registrar un almacenamiento de archivos de mensajeria.");
        }
    }

    private void AgregarSiNoExisteScoped<TServicio, TImplementacion>()
        where TServicio : class
        where TImplementacion : class, TServicio
    {
        if (!ExisteServicio<TServicio>())
        {
            servicios.AddScoped<TServicio, TImplementacion>();
        }
    }

    private void AgregarEstrategiaConversion<TImplementacion>()
        where TImplementacion : class, IEstrategiaConversionMensajeInfobip
    {
        servicios.TryAddEnumerable(ServiceDescriptor.Scoped<IEstrategiaConversionMensajeInfobip, TImplementacion>());
    }

    private void AgregarEstrategiaRenderizado<TImplementacion>()
        where TImplementacion : class, IEstrategiaRenderizadoMensajeContexto
    {
        servicios.TryAddEnumerable(ServiceDescriptor.Scoped<IEstrategiaRenderizadoMensajeContexto, TImplementacion>());
    }

    private void AgregarEstrategiaLecturaSalida<TImplementacion>()
        where TImplementacion : class, IEstrategiaLecturaMensajeSaliente
    {
        servicios.TryAddEnumerable(ServiceDescriptor.Scoped<IEstrategiaLecturaMensajeSaliente, TImplementacion>());
    }

    private void AgregarEstrategiaAdaptacionSalida<TImplementacion>()
        where TImplementacion : class, IEstrategiaAdaptacionSalidaInfobip
    {
        servicios.TryAddEnumerable(ServiceDescriptor.Singleton<IEstrategiaAdaptacionSalidaInfobip, TImplementacion>());
    }

    private void AgregarSiNoExisteSingleton<TServicio, TImplementacion>()
        where TServicio : class
        where TImplementacion : class, TServicio
    {
        if (!ExisteServicio<TServicio>())
        {
            servicios.AddSingleton<TServicio, TImplementacion>();
        }
    }

    private void AgregarSiNoExisteSingleton<TServicio>(TServicio instancia)
        where TServicio : class
    {
        if (!ExisteServicio<TServicio>())
        {
            servicios.AddSingleton(instancia);
        }
    }

    private void AgregarHostedServiceSiNoExiste<TServicio>()
        where TServicio : class, IHostedService
    {
        Type tipoServicio = typeof(TServicio);
        bool registrado = servicios.Any(descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType == tipoServicio);

        if (!registrado)
        {
            servicios.AddHostedService<TServicio>();
        }
    }

    private void ReemplazarSingleton<TServicio>(TServicio instancia)
        where TServicio : class
    {
        RemoverServicios<TServicio>();
        servicios.AddSingleton(instancia);
    }

    private bool ExisteServicio<TServicio>()
    {
        Type tipoServicio = typeof(TServicio);
        return servicios.Any(descriptor => descriptor.ServiceType == tipoServicio);
    }

    private void RemoverServicios<TServicio>()
    {
        Type tipoServicio = typeof(TServicio);

        for (int indice = servicios.Count - 1; indice >= 0; indice--)
        {
            if (servicios[indice].ServiceType == tipoServicio)
            {
                servicios.RemoveAt(indice);
            }
        }
    }

    /// <summary>Si ya había uno, quita lo que registró AddDbContext para que solo quede la última configuración.</summary>
    private void RegistrarContexto(Action<DbContextOptionsBuilder> configurarOpciones)
    {
        RemoverServicios<MensajeriaContextoDB>();
        RemoverServicios<DbContextOptions<MensajeriaContextoDB>>();
        RemoverServicios<IDbContextOptionsConfiguration<MensajeriaContextoDB>>();

        foreach (ServiceDescriptor descriptor in descriptoresOpcionesDbContext)
        {
            servicios.Remove(descriptor);
        }

        descriptoresOpcionesDbContext.Clear();

        HashSet<ServiceDescriptor> opcionesPrevias = servicios
            .Where(descriptor => descriptor.ServiceType == typeof(DbContextOptions))
            .ToHashSet();

        servicios.AddDbContext<MensajeriaContextoDB>(configurarOpciones);

        // AddDbContext añade un DbContextOptions no genérico por registro y no lo reemplaza.
        foreach (ServiceDescriptor descriptor in servicios)
        {
            if (descriptor.ServiceType == typeof(DbContextOptions)
                && !opcionesPrevias.Contains(descriptor))
            {
                descriptoresOpcionesDbContext.Add(descriptor);
            }
        }
    }

    private static string ConstruirCadenaConexionPostgreSql(string cadenaConexion, string? esquema)
    {
        if (string.IsNullOrWhiteSpace(esquema))
        {
            return cadenaConexion;
        }

        NpgsqlConnectionStringBuilder builder = new(cadenaConexion)
        {
            SearchPath = esquema
        };

        return builder.ConnectionString;
    }
}

internal sealed class ManejadorErrorValidacionConexionHttp : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException excepcion)
            when (excepcion.InnerException is InvalidOperationException errorValidacion)
        {
            ExceptionDispatchInfo.Capture(errorValidacion).Throw();
            throw;
        }
    }
}
