using BuilderTest.Infraestructura;
using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.CargarEventosMensajeriaSalidaPendientes;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Salida;
using PER.Mensajeria.Aplicacion.EnvioVentana;
using PER.Mensajeria.Aplicacion.ObtenerMensajeSalidaPendiente;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace BuilderTest;

/// <summary>
/// Pruebas de la fase 6: un envio fuera de la ventana de 24 h no llega al canal,
/// queda como <c>bloqueado_ventana</c> y genera una notificacion al administrador.
/// </summary>
public class VentanaConversacionEnvioTest
{
    private const string Cuenta = "573000000000";
    private const string TelefonoUsuario = "573001112233";
    private const string ContenidoLargo = "contenido de prueba que supera los doscientos caracteres "
        + "para comprobar que el extracto de la notificacion se recorta correctamente sin "
        + "perder el inicio del mensaje y sin superar el limite configurado de la fase seis "
        + "de la ventana de veinticuatro horas de WhatsApp y sus notificaciones";

    [Fact]
    public async Task Enviar_FueraDeVentana_DebeBloquearYNotificar()
    {
        await using EscenarioVentanaEnvio escenario = await EscenarioVentanaEnvio.CrearAsync();
        EnvioSembrado envio = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            ContenidoLargo,
            conEntranteReciente: false);
        MensajeriaWorker worker = escenario.CrearWorker();
        DTOEnvioMensajePendiente pendiente = await escenario.ObtenerPendienteAsync(
            envio.IDEnvioMensaje);

        await worker.ProcesarSalidaAsync(pendiente, CancellationToken.None);

        Assert.Equal(0, escenario.Comunicacion.CantidadEnvios);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOEnvioMensaje envioActual = await contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == envio.IDEnvioMensaje);
        DAONotificacionAdministrador notificacion = await contexto.NotificacionesAdministrador
            .AsNoTracking()
            .Include(notificacionActual => notificacionActual.Datos)
            .SingleAsync();

        Assert.Equal(EstadoEnvioMensajeConstante.BloqueadoVentana, envioActual.IDEstadoEnvioMensaje);
        Assert.Equal(1, envioActual.Intentos);
        Assert.NotNull(envioActual.FechaUltimoIntento);
        Assert.Null(envioActual.FechaEnviado);
        Assert.Contains("ventana de 24 h", envioActual.Error, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(
            TipoNotificacionAdministradorConstante.EnvioBloqueadoVentana,
            notificacion.IDTipoNotificacionAdministrador);
        Assert.Equal(envio.IDMensaje, notificacion.IDMensaje);
        Assert.Equal(escenario.IDConversacion, notificacion.IDConversacion);
        Assert.Equal("Envío bloqueado por la ventana de 24 h", notificacion.Resumen);

        Dictionary<string, string> datos = notificacion.Datos.ToDictionary(
            dato => dato.Clave,
            dato => dato.Valor,
            StringComparer.Ordinal);

        Assert.Equal(escenario.IDConversacion.ToString(), datos["conversacion"]);
        Assert.Equal(envio.IDMensaje.ToString(), datos["mensaje"]);
        Assert.Equal(envio.IDEnvioMensaje.ToString(), datos["envio"]);
        Assert.Equal(TelefonoUsuario, datos["destinatario"]);
        Assert.Equal(string.Empty, datos["fechaUltimoEntrante"]);
        Assert.Equal(string.Empty, datos["horasTranscurridas"]);
        Assert.Equal(TipoMensajeConstante.Texto, datos["tipoMensaje"]);
        Assert.Equal(200, datos["extractoContenido"].Length);
        Assert.Equal(ContenidoLargo[..200], datos["extractoContenido"]);

        Assert.Contains(
            escenario.RegistroLogger.Entradas,
            entrada => entrada.Nivel == LogLevel.Warning
                && entrada.Mensaje.Contains("ventana", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Enviar_DentroDeVentana_DebeEnviarse()
    {
        await using EscenarioVentanaEnvio escenario = await EscenarioVentanaEnvio.CrearAsync();
        EnvioSembrado envio = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            "respuesta dentro de la ventana",
            conEntranteReciente: true);
        MensajeriaWorker worker = escenario.CrearWorker();
        DTOEnvioMensajePendiente pendiente = await escenario.ObtenerPendienteAsync(
            envio.IDEnvioMensaje);

        await worker.ProcesarSalidaAsync(pendiente, CancellationToken.None);

        Assert.Equal(1, escenario.Comunicacion.CantidadEnvios);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOEnvioMensaje envioActual = await contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == envio.IDEnvioMensaje);

        Assert.Equal(EstadoEnvioMensajeConstante.Enviado, envioActual.IDEstadoEnvioMensaje);
        Assert.Equal(1, envioActual.Intentos);
        Assert.Null(envioActual.Error);
        Assert.Empty(await contexto.NotificacionesAdministrador.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task EnvioBloqueado_NoDebeRecargarseAlArrancar()
    {
        await using EscenarioVentanaEnvio escenario = await EscenarioVentanaEnvio.CrearAsync();
        EnvioSembrado bloqueado = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            "se bloqueara",
            conEntranteReciente: false);
        MensajeriaWorker worker = escenario.CrearWorker();
        DTOEnvioMensajePendiente pendienteBloqueado = await escenario.ObtenerPendienteAsync(
            bloqueado.IDEnvioMensaje);
        await worker.ProcesarSalidaAsync(pendienteBloqueado, CancellationToken.None);

        EnvioSembrado pendiente = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            "sigue pendiente",
            conEntranteReciente: true);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        ICargarEventosMensajeriaSalidaPendientesAplicacion cargar = alcance.ServiceProvider
            .GetRequiredService<ICargarEventosMensajeriaSalidaPendientesAplicacion>();
        List<EventoMensajeriaSalida> eventos = await cargar.EjecutarAsync(CancellationToken.None);

        Assert.Contains(eventos, evento => evento.IDEnvioMensaje == pendiente.IDEnvioMensaje);
        Assert.DoesNotContain(
            eventos,
            evento => evento.IDEnvioMensaje == bloqueado.IDEnvioMensaje);
    }

    [Fact]
    public async Task Interactivo_FueraDeVentana_DebeBloquearse()
    {
        await using EscenarioVentanaEnvio escenario = await EscenarioVentanaEnvio.CrearAsync();
        EnvioSembrado envio = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Botones,
            "¿Confirmas la cita?",
            conEntranteReciente: false);
        MensajeriaWorker worker = escenario.CrearWorker();
        DTOEnvioMensajePendiente pendiente = await escenario.ObtenerPendienteAsync(
            envio.IDEnvioMensaje);

        await worker.ProcesarSalidaAsync(pendiente, CancellationToken.None);

        Assert.Equal(0, escenario.Comunicacion.CantidadEnvios);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOEnvioMensaje envioActual = await contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == envio.IDEnvioMensaje);
        DAONotificacionAdministrador notificacion = await contexto.NotificacionesAdministrador
            .AsNoTracking()
            .Include(notificacionActual => notificacionActual.Datos)
            .SingleAsync();

        Assert.Equal(EstadoEnvioMensajeConstante.BloqueadoVentana, envioActual.IDEstadoEnvioMensaje);
        Assert.Equal(
            TipoNotificacionAdministradorConstante.EnvioBloqueadoVentana,
            notificacion.IDTipoNotificacionAdministrador);
        Assert.Equal(
            TipoMensajeConstante.Botones,
            notificacion.Datos.Single(dato => dato.Clave == "tipoMensaje").Valor);
    }

    [Fact]
    public async Task Enviar_FueraDeVentanaConPlantilla_DebeEnviarPlantilla()
    {
        ConfiguracionPlantillaFueraDeVentana configuracion = new()
        {
            NombrePlantilla = "test_whatsapp_template_es",
            Idioma = "es",
            Marcadores = contexto =>
            [
                contexto.NombreParticipante ?? "cliente",
                contexto.Telefono
            ]
        };
        await using EscenarioVentanaEnvio escenario =
            await EscenarioVentanaEnvio.CrearAsync(configuracion);
        EnvioSembrado envio = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            "respuesta fuera de la ventana",
            conEntranteReciente: false);
        MensajeriaWorker worker = escenario.CrearWorker();
        DTOEnvioMensajePendiente pendiente = await escenario.ObtenerPendienteAsync(
            envio.IDEnvioMensaje);

        await worker.ProcesarSalidaAsync(pendiente, CancellationToken.None);

        DTOEnvioMensajePendiente recibido = Assert.Single(
            escenario.Comunicacion.MensajesRecibidos);
        Assert.NotNull(recibido.Plantilla);
        Assert.Equal("test_whatsapp_template_es", recibido.Plantilla.NombrePlantilla);
        Assert.Equal("es", recibido.Plantilla.Idioma);
        Assert.Equal(
            new[] { "cliente", TelefonoUsuario },
            recibido.Plantilla.Marcadores);
        Assert.Equal(
            EstrategiaAdaptacionPlantillaInfobip.TipoMensaje,
            recibido.Mensaje.TipoMensaje);
        Assert.Equal("respuesta fuera de la ventana", recibido.Mensaje.Contenido);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOEnvioMensaje envioActual = await contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == envio.IDEnvioMensaje);

        Assert.Equal(EstadoEnvioMensajeConstante.Enviado, envioActual.IDEstadoEnvioMensaje);
        Assert.Equal(1, envioActual.Intentos);
        Assert.Null(envioActual.Error);
        Assert.NotNull(envioActual.FechaEnviado);
        Assert.Empty(await contexto.NotificacionesAdministrador.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Enviar_VariosFueraDeVentana_SoloUnaPlantilla()
    {
        ConfiguracionPlantillaFueraDeVentana configuracion = new()
        {
            NombrePlantilla = "test_whatsapp_template_es",
            Idioma = "es",
            Marcadores = _ => ["Mario"]
        };
        await using EscenarioVentanaEnvio escenario =
            await EscenarioVentanaEnvio.CrearAsync(configuracion);
        EnvioSembrado primero = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            "primera respuesta",
            conEntranteReciente: false);
        EnvioSembrado segundo = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            "segunda respuesta",
            conEntranteReciente: false);
        MensajeriaWorker worker = escenario.CrearWorker();
        DTOEnvioMensajePendiente pendientePrimero = await escenario.ObtenerPendienteAsync(
            primero.IDEnvioMensaje);
        DTOEnvioMensajePendiente pendienteSegundo = await escenario.ObtenerPendienteAsync(
            segundo.IDEnvioMensaje);

        await worker.ProcesarSalidaAsync(pendientePrimero, CancellationToken.None);
        await worker.ProcesarSalidaAsync(pendienteSegundo, CancellationToken.None);

        DTOEnvioMensajePendiente recibido = Assert.Single(
            escenario.Comunicacion.MensajesRecibidos);
        Assert.NotNull(recibido.Plantilla);
        Assert.Equal(primero.IDEnvioMensaje, recibido.IDEnvioMensaje);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOEnvioMensaje envioPrimero = await contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == primero.IDEnvioMensaje);
        DAOEnvioMensaje envioSegundo = await contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == segundo.IDEnvioMensaje);
        List<DAONotificacionAdministrador> notificaciones = await contexto
            .NotificacionesAdministrador
            .AsNoTracking()
            .ToListAsync();

        Assert.Equal(EstadoEnvioMensajeConstante.Enviado, envioPrimero.IDEstadoEnvioMensaje);
        Assert.Equal(
            EstadoEnvioMensajeConstante.BloqueadoVentana,
            envioSegundo.IDEstadoEnvioMensaje);
        DAONotificacionAdministrador notificacion = Assert.Single(notificaciones);
        Assert.Equal(
            TipoNotificacionAdministradorConstante.EnvioBloqueadoVentana,
            notificacion.IDTipoNotificacionAdministrador);
        Assert.Equal(segundo.IDMensaje, notificacion.IDMensaje);
    }

    [Theory]
    [InlineData(23, true)]
    [InlineData(25, false)]
    public async Task Ventana_ConZonaLocalDistintaDeUtc_UsaLaHoraLocal(
        int horasDesdeUltimoEntrante,
        bool ventanaAbierta)
    {
        TimeZoneInfo zonaMenosCuatro = TimeZoneInfo.CreateCustomTimeZone(
            "UTC-04-prueba",
            TimeSpan.FromHours(-4),
            "UTC-04 de prueba",
            "UTC-04 de prueba");
        DateTimeOffset ahoraUtc = new(2026, 11, 6, 18, 0, 0, TimeSpan.Zero);
        DateTime ahoraLocal = TimeZoneInfo.ConvertTime(ahoraUtc, zonaMenosCuatro).DateTime;
        TimeProviderPrueba reloj = new(ahoraUtc, zonaMenosCuatro);
        await using EscenarioVentanaEnvio escenario =
            await EscenarioVentanaEnvio.CrearAsync(reloj: reloj);
        await escenario.SembrarEntranteAsync(
            ahoraLocal.AddHours(-horasDesdeUltimoEntrante));
        EnvioSembrado envio = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            "respuesta con la ventana calculada en hora local",
            conEntranteReciente: false);
        MensajeriaWorker worker = escenario.CrearWorker();
        DTOEnvioMensajePendiente pendiente = await escenario.ObtenerPendienteAsync(
            envio.IDEnvioMensaje);

        await worker.ProcesarSalidaAsync(pendiente, CancellationToken.None);

        Assert.Equal(ventanaAbierta ? 1 : 0, escenario.Comunicacion.CantidadEnvios);
    }

    [Fact]
    public async Task Enviar_FueraDeVentanaSinPlantilla_SigueBloqueando()
    {
        await using EscenarioVentanaEnvio escenario = await EscenarioVentanaEnvio.CrearAsync();
        EnvioSembrado envio = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            "sin plantilla",
            conEntranteReciente: false);
        MensajeriaWorker worker = escenario.CrearWorker();
        DTOEnvioMensajePendiente pendiente = await escenario.ObtenerPendienteAsync(
            envio.IDEnvioMensaje);

        await worker.ProcesarSalidaAsync(pendiente, CancellationToken.None);

        Assert.Equal(0, escenario.Comunicacion.CantidadEnvios);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOEnvioMensaje envioActual = await contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == envio.IDEnvioMensaje);
        DAONotificacionAdministrador notificacion = await contexto
            .NotificacionesAdministrador
            .AsNoTracking()
            .SingleAsync();

        Assert.Equal(EstadoEnvioMensajeConstante.BloqueadoVentana, envioActual.IDEstadoEnvioMensaje);
        Assert.Equal(
            TipoNotificacionAdministradorConstante.EnvioBloqueadoVentana,
            notificacion.IDTipoNotificacionAdministrador);
    }

    [Fact]
    public async Task Plantilla_ClienteRespondeYVuelveACerrarse_DebeEnviarOtraPlantilla()
    {
        DateTimeOffset marcaInicialUtc = new(
            2020,
            1,
            1,
            10,
            0,
            0,
            TimeSpan.Zero);
        TimeZoneInfo zonaUtcMasCinco = TimeZoneInfo.CreateCustomTimeZone(
            "UTC+05-prueba",
            TimeSpan.FromHours(5),
            "UTC+05 de prueba",
            "UTC+05 de prueba");
        TimeProviderPrueba reloj = new(marcaInicialUtc, zonaUtcMasCinco);
        ConfiguracionPlantillaFueraDeVentana configuracion = new()
        {
            NombrePlantilla = "test_whatsapp_template_es",
            Idioma = "es",
            Marcadores = _ => ["Mario"]
        };
        await using EscenarioVentanaEnvio escenario =
            await EscenarioVentanaEnvio.CrearAsync(configuracion, reloj);

        EnvioSembrado primeraSalida = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            "plantilla inicial",
            conEntranteReciente: false);
        MensajeriaWorker worker = escenario.CrearWorker();
        DTOEnvioMensajePendiente primerPendiente = await escenario.ObtenerPendienteAsync(
            primeraSalida.IDEnvioMensaje);
        await worker.ProcesarSalidaAsync(primerPendiente, CancellationToken.None);

        Assert.Single(escenario.Comunicacion.MensajesRecibidos);

        await escenario.SembrarIntentoPlantillaAsync(
            primeraSalida.IDEnvioMensaje,
            TimeZoneInfo.ConvertTimeFromUtc(
                marcaInicialUtc.UtcDateTime,
                zonaUtcMasCinco));
        await escenario.SembrarEntranteAsync(
            TimeZoneInfo.ConvertTime(
                marcaInicialUtc.AddHours(1),
                zonaUtcMasCinco).DateTime);
        escenario.Reloj.Ahora = marcaInicialUtc.AddHours(26);

        EnvioSembrado segundaSalida = await escenario.SembrarEnvioAsync(
            TipoMensajeConstante.Texto,
            "nueva respuesta tras el cierre",
            conEntranteReciente: false);
        DTOEnvioMensajePendiente segundoPendiente = await escenario.ObtenerPendienteAsync(
            segundaSalida.IDEnvioMensaje);
        await worker.ProcesarSalidaAsync(segundoPendiente, CancellationToken.None);

        IReadOnlyList<DTOEnvioMensajePendiente> recibidos =
            escenario.Comunicacion.MensajesRecibidos;
        Assert.Equal(2, recibidos.Count);
        Assert.NotNull(recibidos[1].Plantilla);
        Assert.Equal(segundaSalida.IDEnvioMensaje, recibidos[1].IDEnvioMensaje);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOEnvioMensaje envioSegundo = await contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == segundaSalida.IDEnvioMensaje);

        Assert.Equal(EstadoEnvioMensajeConstante.Enviado, envioSegundo.IDEstadoEnvioMensaje);
        Assert.Empty(await contexto.NotificacionesAdministrador.AsNoTracking().ToListAsync());
    }

    private sealed class EscenarioVentanaEnvio : IAsyncDisposable
    {
        private readonly EsquemaPruebaMensajeria esquema;
        private readonly ServiceProvider servicios;

        private EscenarioVentanaEnvio(
            EsquemaPruebaMensajeria esquema,
            ServiceProvider servicios,
            ComunicacionPrueba comunicacion,
            RegistroLoggerPrueba registroLogger,
            TimeProviderPrueba reloj,
            long idConversacion,
            long idLineaConversacion)
        {
            this.esquema = esquema;
            this.servicios = servicios;
            Comunicacion = comunicacion;
            RegistroLogger = registroLogger;
            Reloj = reloj;
            IDConversacion = idConversacion;
            IDLineaConversacion = idLineaConversacion;
        }

        public ComunicacionPrueba Comunicacion { get; }

        public RegistroLoggerPrueba RegistroLogger { get; }

        public TimeProviderPrueba Reloj { get; }

        public ServiceProvider Servicios => servicios;

        public long IDConversacion { get; }

        public long IDLineaConversacion { get; }

        public static async Task<EscenarioVentanaEnvio> CrearAsync(
            ConfiguracionPlantillaFueraDeVentana? configuracionPlantilla = null,
            TimeProviderPrueba? reloj = null)
        {
            EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
                MotorBaseDatosMigracion.PostgreSql,
                "ventana_envio",
                incluirInfobip: true);
            RegistroLoggerPrueba registroLogger = new();
            ComunicacionPrueba comunicacion = new();
            TimeProviderPrueba relojFinal = reloj
                ?? new TimeProviderPrueba(DateTimeOffset.UtcNow);

            ServiceCollection servicios = new();
            servicios.AddLogging(logging =>
                logging.AddProvider(new LoggerProviderPrueba(registroLogger)));
            servicios.AddSingleton(comunicacion);
            servicios.AddSingleton<TimeProvider>(relojFinal);
            servicios.AgregarMensajeria(builder =>
            {
                builder.UsarPostgreSQL(esquema.ConnectionString, esquema.Esquema);
                builder.AgregarWorkerMensajeria<ComunicacionPrueba>();

                if (configuracionPlantilla is not null)
                {
                    builder.ConfigurarPlantillaFueraDeVentana(configuracionPlantilla);
                }
            });

            ServiceProvider proveedor = servicios.BuildServiceProvider(
                new ServiceProviderOptions
                {
                    ValidateScopes = true
                });

            (long idConversacion, long idLineaConversacion) = await SembrarConversacionAsync(
                proveedor);

            return new EscenarioVentanaEnvio(
                esquema,
                proveedor,
                comunicacion,
                registroLogger,
                relojFinal,
                idConversacion,
                idLineaConversacion);
        }

        public MensajeriaWorker CrearWorker()
        {
            return ActivatorUtilities.CreateInstance<MensajeriaWorker>(servicios);
        }

        public async Task<DTOEnvioMensajePendiente> ObtenerPendienteAsync(long idEnvioMensaje)
        {
            await using AsyncServiceScope alcance = servicios.CreateAsyncScope();
            IObtenerMensajeSalidaPendienteAplicacion obtener = alcance.ServiceProvider
                .GetRequiredService<IObtenerMensajeSalidaPendienteAplicacion>();
            DTOEnvioMensajePendiente? mensaje = await obtener.EjecutarAsync(
                idEnvioMensaje,
                CancellationToken.None);

            Assert.NotNull(mensaje);
            return mensaje!;
        }

        public async Task SembrarIntentoPlantillaAsync(
            long idEnvioMensaje,
            DateTime fechaInicioLocal)
        {
            await using AsyncServiceScope alcance = servicios.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();

            contexto.IntentosEnvioMensajeInfobip.Add(new DAOIntentoEnvioMensajeInfobip
            {
                IDEnvioMensaje = idEnvioMensaje,
                NumeroIntento = 1,
                IDEstado = "aceptado",
                Endpoint = EstrategiaAdaptacionPlantillaInfobip.Endpoint,
                FechaInicio = DateTime.SpecifyKind(
                    fechaInicioLocal,
                    DateTimeKind.Unspecified),
                FechaFinalizacion = DateTime.SpecifyKind(
                    fechaInicioLocal,
                    DateTimeKind.Unspecified)
            });
            await contexto.SaveChangesAsync();
        }

        public async Task SembrarEntranteAsync(DateTime fechaLocal)
        {
            await using AsyncServiceScope alcance = servicios.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DateTime fechaCreacion = DateTime.Now;

            contexto.Mensajes.Add(new DAOMensaje
            {
                IDLineaConversacion = IDLineaConversacion,
                IDTipoMensaje = TipoMensajeConstante.Texto,
                IDDireccionMensaje = DireccionMensajeConstante.Entrada,
                TelefonoOrigen = TelefonoUsuario,
                TelefonoDestino = Cuenta,
                Contenido = "respuesta del cliente",
                FechaMensaje = DateTime.SpecifyKind(
                    fechaLocal,
                    DateTimeKind.Unspecified),
                FechaCreacion = fechaCreacion,
                FechaActualizacion = fechaCreacion
            });
            await contexto.SaveChangesAsync();
        }

        public async Task<EnvioSembrado> SembrarEnvioAsync(
            string tipoMensaje,
            string contenido,
            bool conEntranteReciente)
        {
            await using AsyncServiceScope alcance = servicios.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DateTime fecha = DateTime.Now;

            if (conEntranteReciente)
            {
                contexto.Mensajes.Add(new DAOMensaje
                {
                    IDLineaConversacion = IDLineaConversacion,
                    IDTipoMensaje = TipoMensajeConstante.Texto,
                    IDDireccionMensaje = DireccionMensajeConstante.Entrada,
                    TelefonoOrigen = TelefonoUsuario,
                    TelefonoDestino = Cuenta,
                    Contenido = "mensaje entrante reciente",
                    FechaMensaje = fecha.AddHours(-1),
                    FechaCreacion = fecha,
                    FechaActualizacion = fecha
                });
            }

            DAOMensaje mensaje = new()
            {
                IDLineaConversacion = IDLineaConversacion,
                IDTipoMensaje = tipoMensaje,
                IDDireccionMensaje = DireccionMensajeConstante.Salida,
                TelefonoOrigen = Cuenta,
                TelefonoDestino = TelefonoUsuario,
                Contenido = contenido,
                FechaMensaje = fecha,
                FechaCreacion = fecha,
                FechaActualizacion = fecha
            };
            contexto.Mensajes.Add(mensaje);
            await contexto.SaveChangesAsync();

            if (tipoMensaje == TipoMensajeConstante.Botones)
            {
                contexto.MensajesInteractivos.Add(new DAOMensajeInteractivo
                {
                    IDMensaje = mensaje.ID,
                    Encabezado = "Cita",
                    Pie = "Pie",
                    TextoBoton = "Abrir"
                });
                await contexto.SaveChangesAsync();
            }

            DAOEnvioMensaje envio = new()
            {
                IDMensaje = mensaje.ID,
                IDEstadoEnvioMensaje = EstadoEnvioMensajeConstante.Pendiente,
                Intentos = 0,
                FechaCreacion = fecha
            };
            contexto.EnviosMensaje.Add(envio);
            await contexto.SaveChangesAsync();

            return new EnvioSembrado(mensaje.ID, envio.ID);
        }

        public async ValueTask DisposeAsync()
        {
            await servicios.DisposeAsync();
            await esquema.DisposeAsync();
        }

        private static async Task<(long IDConversacion, long IDLineaConversacion)>
            SembrarConversacionAsync(ServiceProvider proveedor)
        {
            await using AsyncServiceScope alcance = proveedor.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DateTime fecha = DateTime.Now;
            DAOCanalComunicacion canal = await contexto.CanalesComunicacion
                .SingleAsync(canalActual => canalActual.Canal == "whatsapp");

            DAOCuentaCanal cuenta = new()
            {
                IDCanalComunicacion = canal.ID,
                Cuenta = Cuenta,
                Descripcion = "Cuenta de prueba",
                Activa = true
            };
            contexto.CuentasCanal.Add(cuenta);
            await contexto.SaveChangesAsync();

            DAOParticipanteConversacion participante = new()
            {
                IDTipoParticipanteConversacion = "telefono",
                IdentificadorParticipante = TelefonoUsuario
            };
            contexto.ParticipantesConversacion.Add(participante);
            await contexto.SaveChangesAsync();

            DAOConversacion conversacion = new()
            {
                IDCuentaCanal = cuenta.ID,
                FechaCreacion = fecha,
                FechaActualizacion = fecha
            };
            contexto.Conversaciones.Add(conversacion);
            await contexto.SaveChangesAsync();

            contexto.ConversacionesParticipantes.Add(new DAOConversacionParticipante
            {
                IDConversacion = conversacion.ID,
                IDParticipanteConversacion = participante.ID,
                FechaUnion = fecha,
                Activo = true
            });

            DAOLineaConversacion linea = new()
            {
                IDConversacion = conversacion.ID,
                FechaInicio = fecha,
                FechaUltimaActividad = fecha,
                Activa = true
            };
            contexto.LineasConversacion.Add(linea);
            await contexto.SaveChangesAsync();

            return (conversacion.ID, linea.ID);
        }
    }

    private sealed record EnvioSembrado(long IDMensaje, long IDEnvioMensaje);

    private sealed class ComunicacionPrueba : IComunicacionMensajeriaAPI
    {
        private int cantidadEnvios;
        private readonly List<DTOEnvioMensajePendiente> mensajesRecibidos = [];

        public int CantidadEnvios => Volatile.Read(ref cantidadEnvios);

        public IReadOnlyList<DTOEnvioMensajePendiente> MensajesRecibidos
        {
            get
            {
                lock (mensajesRecibidos)
                {
                    return mensajesRecibidos.ToList();
                }
            }
        }

        public Task<DTORegistrarMensajeEntranteSolicitud> EsperarMensajeEntranteAsync(
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException("La prueba no espera mensajes entrantes.");
        }

        public Task<DTOResultadoEnvioMensaje> EnviarMensajeAsync(
            DTOEnvioMensajePendiente mensaje,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int numero = Interlocked.Increment(ref cantidadEnvios);

            lock (mensajesRecibidos)
            {
                mensajesRecibidos.Add(mensaje);
            }

            return Task.FromResult(new DTOResultadoEnvioMensaje
            {
                IDEnvioMensaje = mensaje.IDEnvioMensaje,
                Estado = EstadoEnvioMensajeConstante.Enviado,
                IdentificadorExternoMensaje = $"message-{numero}"
            });
        }
    }
}
