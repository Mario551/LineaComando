using BuilderTest.Infraestructura;
using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Salida;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Servicio.Mensaje;

namespace BuilderTest.Multimedia;

/// <summary>
/// Pruebas con base de datos real de la politica de fallos de los envios con
/// multimedia: el resto de la respuesta se envia primero y el medio fallido se
/// reintenta al final de la cola.
/// </summary>
public class EnvioMultimediaComandoTest
{
    private const string NombreProveedor = "catalogo";
    private const string Cuenta = "573000000000";
    private const string TelefonoUsuario = "573001112233";
    private const string ClaveImagen = "catalogo/foto-1";

    [Fact]
    public async Task RespuestaConMedioQueFallaUnaVez_DebeEnviarElRestoYReintentarAlFinal()
    {
        await using EscenarioEnvioMultimedia escenario = await EscenarioEnvioMultimedia.CrearAsync();
        MensajeSembrado texto1 = await escenario.SembrarTextoAsync("primero");
        MensajeSembrado imagen = await escenario.SembrarImagenAsync();
        MensajeSembrado texto2 = await escenario.SembrarTextoAsync("segundo");
        escenario.ProveedorUrl.FallosRestantes = 1;

        await escenario.EjecutarAsync([texto1, imagen, texto2]);

        Assert.Equal(
            [TipoMensajeConstante.Texto, TipoMensajeConstante.Texto, TipoMensajeConstante.Imagen],
            escenario.Comunicacion.Envios.Select(envio => envio.TipoMensaje));
        Assert.Equal(
            $"https://cdn.ejemplo.test/{ClaveImagen}",
            escenario.Comunicacion.Envios[2].UbicacionArchivo);
        Assert.Equal(2, escenario.ProveedorUrl.Llamadas);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje
            .AsNoTracking()
            .SingleAsync(archivoActual => archivoActual.IDMensaje == imagen.IDMensaje);

        Assert.Equal(ClaveImagen, archivo.UbicacionArchivo);
        Assert.Empty(await contexto.NotificacionesAdministrador.AsNoTracking().ToListAsync());
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task MedioQueFallaDosVeces_DebeQuedarFallidoYNotificar()
    {
        await using EscenarioEnvioMultimedia escenario = await EscenarioEnvioMultimedia.CrearAsync();
        MensajeSembrado texto1 = await escenario.SembrarTextoAsync("primero");
        MensajeSembrado imagen = await escenario.SembrarImagenAsync();
        MensajeSembrado texto2 = await escenario.SembrarTextoAsync("segundo");
        escenario.ProveedorUrl.FallaSiempre = true;

        await escenario.EjecutarAsync(
            [texto1, imagen, texto2],
            () => escenario.ExisteEnvioFallidoYNotificadoAsync(imagen.IDEnvioMensaje));

        Assert.Equal(
            [TipoMensajeConstante.Texto, TipoMensajeConstante.Texto],
            escenario.Comunicacion.Envios.Select(envio => envio.TipoMensaje));
        Assert.Equal(2, escenario.ProveedorUrl.Llamadas);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOEnvioMensaje envio = await contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == imagen.IDEnvioMensaje);
        DAONotificacionAdministrador notificacion = await contexto.NotificacionesAdministrador
            .AsNoTracking()
            .Include(notificacionActual => notificacionActual.Datos)
            .SingleAsync();

        Assert.Equal(EstadoEnvioMensajeConstante.Fallido, envio.IDEstadoEnvioMensaje);
        Assert.Equal(2, envio.Intentos);
        Assert.Contains("no esta disponible", envio.Error, StringComparison.Ordinal);
        Assert.Equal(
            TipoNotificacionAdministradorConstante.EnvioMultimediaFallido,
            notificacion.IDTipoNotificacionAdministrador);
        Assert.Equal(imagen.IDMensaje, notificacion.IDMensaje);
        Assert.Equal(escenario.IDConversacion, notificacion.IDConversacion);

        Dictionary<string, string> datos = notificacion.Datos.ToDictionary(
            dato => dato.Clave,
            dato => dato.Valor,
            StringComparer.Ordinal);
        Assert.Equal(NombreProveedor, datos["proveedor"]);
        Assert.Equal(ClaveImagen, datos["clave"]);
        Assert.Equal("entrada:1", datos["identificadorMultimedia"]);
        Assert.Contains("no esta disponible", datos["errorIntento1"], StringComparison.Ordinal);
        Assert.Contains("no esta disponible", datos["errorIntento2"], StringComparison.Ordinal);
        Assert.Equal(
            imagen.IDEnvioMensaje.ToString(),
            datos["envio"]);

        Assert.Contains(
            escenario.RegistroLogger.Entradas,
            entrada => entrada.Nivel == LogLevel.Error
                && entrada.Mensaje.Contains("multimedia", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task MensajeSinMedios_ComportamientoActual()
    {
        await using EscenarioEnvioMultimedia escenario = await EscenarioEnvioMultimedia.CrearAsync();
        MensajeSembrado texto = await escenario.SembrarTextoAsync("solo texto");

        await escenario.EjecutarAsync([texto]);

        Assert.Single(escenario.Comunicacion.Envios);
        Assert.Equal(TipoMensajeConstante.Texto, escenario.Comunicacion.Envios[0].TipoMensaje);
        Assert.Equal(0, escenario.ProveedorUrl.Llamadas);

        await using AsyncServiceScope alcance = escenario.Servicios.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOEnvioMensaje envio = await contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == texto.IDEnvioMensaje);

        Assert.Equal(EstadoEnvioMensajeConstante.Enviado, envio.IDEstadoEnvioMensaje);
        Assert.Equal(1, envio.Intentos);
        Assert.Empty(await contexto.NotificacionesAdministrador.AsNoTracking().ToListAsync());
        escenario.RegistroLogger.AssertSinErrores();
    }

    private sealed class EscenarioEnvioMultimedia : IAsyncDisposable
    {
        private readonly EsquemaPruebaMensajeria esquema;
        private readonly MensajeriaWorker worker;

        private EscenarioEnvioMultimedia(
            EsquemaPruebaMensajeria esquema,
            ServiceProvider servicios,
            MensajeriaWorker worker,
            ComunicacionPrueba comunicacion,
            ProveedorUrlPrueba proveedorUrl,
            RegistroLoggerPrueba registroLogger,
            IColaEventosMensajeriaSalidaServicio cola,
            long idConversacion,
            long idLineaConversacion)
        {
            this.esquema = esquema;
            this.worker = worker;
            Servicios = servicios;
            Comunicacion = comunicacion;
            ProveedorUrl = proveedorUrl;
            RegistroLogger = registroLogger;
            Cola = cola;
            IDConversacion = idConversacion;
            IDLineaConversacion = idLineaConversacion;
        }

        public ServiceProvider Servicios { get; }

        public ComunicacionPrueba Comunicacion { get; }

        public ProveedorUrlPrueba ProveedorUrl { get; }

        public RegistroLoggerPrueba RegistroLogger { get; }

        public IColaEventosMensajeriaSalidaServicio Cola { get; }

        public long IDConversacion { get; }

        public long IDLineaConversacion { get; }

        public static async Task<EscenarioEnvioMultimedia> CrearAsync()
        {
            EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
                MotorBaseDatosMigracion.PostgreSql,
                "envio_multimedia");
            RegistroLoggerPrueba registroLogger = new();
            ProveedorUrlPrueba proveedorUrl = new();
            ComunicacionPrueba comunicacion = new();

            ServiceCollection servicios = new();
            servicios.AddLogging(logging =>
                logging.AddProvider(new LoggerProviderPrueba(registroLogger)));
            servicios.AgregarMensajeria(builder =>
            {
                builder.UsarPostgreSQL(esquema.ConnectionString, esquema.Esquema);
                builder.ConfigurarMultimediaComando(
                    new ConfiguracionMultimediaComando
                    {
                        VerificarUrlAntesDeEnviar = false
                    });
                builder.AgregarProveedorUrlMultimedia(
                    NombreProveedor,
                    _ => proveedorUrl);
            });

            ServiceProvider proveedorServicios = servicios.BuildServiceProvider(
                new ServiceProviderOptions
                {
                    ValidateScopes = true
                });

            (long idConversacion, long idLineaConversacion) = await SembrarConversacionAsync(
                proveedorServicios);

            MensajeriaWorker worker = new(
                comunicacion,
                [comunicacion],
                proveedorServicios.GetRequiredService<IMensajeServicio>(),
                proveedorServicios.GetRequiredService<IColaEventosMensajeriaSalidaServicio>(),
                proveedorServicios.GetRequiredService<IServiceScopeFactory>(),
                proveedorServicios.GetRequiredService<ILoggerFactory>()
                    .CreateLogger<MensajeriaWorker>(),
                proveedorServicios.GetRequiredService<IPreparadorUrlMultimediaEnvio>());

            return new EscenarioEnvioMultimedia(
                esquema,
                proveedorServicios,
                worker,
                comunicacion,
                proveedorUrl,
                registroLogger,
                proveedorServicios.GetRequiredService<IColaEventosMensajeriaSalidaServicio>(),
                idConversacion,
                idLineaConversacion);
        }

        public async Task<MensajeSembrado> SembrarTextoAsync(string contenido)
        {
            return await SembrarMensajeAsync(
                TipoMensajeConstante.Texto,
                contenido,
                null);
        }

        public async Task<MensajeSembrado> SembrarImagenAsync()
        {
            return await SembrarMensajeAsync(
                TipoMensajeConstante.Imagen,
                "foto",
                ClaveImagen);
        }

        public async Task EjecutarAsync(
            IReadOnlyList<MensajeSembrado> mensajes,
            Func<Task<bool>>? terminado = null)
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
            Task salida = worker.EjecutarSalidaAsync(timeout.Token);

            foreach (MensajeSembrado mensaje in mensajes)
            {
                Cola.Publicar(new EventoMensajeriaSalida
                {
                    IDEnvioMensaje = mensaje.IDEnvioMensaje,
                    FechaCreacion = DateTime.Now
                });
            }

            try
            {
                await EsperarAsync(
                    terminado ?? (() => TodosResueltosAsync(mensajes)),
                    timeout.Token);
            }
            finally
            {
                timeout.Cancel();

                try
                {
                    await salida;
                }
                catch (OperationCanceledException)
                {
                }
            }
        }

        public async Task<bool> ExisteEnvioFallidoYNotificadoAsync(long idEnvioMensaje)
        {
            await using AsyncServiceScope alcance = Servicios.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();

            bool envioFallido = await contexto.EnviosMensaje
                .AsNoTracking()
                .AnyAsync(envio => envio.ID == idEnvioMensaje
                    && envio.IDEstadoEnvioMensaje == EstadoEnvioMensajeConstante.Fallido);
            bool notificado = await contexto.NotificacionesAdministrador
                .AsNoTracking()
                .AnyAsync(notificacion =>
                    notificacion.IDTipoNotificacionAdministrador
                        == TipoNotificacionAdministradorConstante.EnvioMultimediaFallido);

            return envioFallido && notificado;
        }

        public async ValueTask DisposeAsync()
        {
            await Servicios.DisposeAsync();
            await esquema.DisposeAsync();
        }

        private async Task<bool> TodosResueltosAsync(
            IReadOnlyList<MensajeSembrado> mensajes)
        {
            await using AsyncServiceScope alcance = Servicios.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            List<long> ids = mensajes.Select(mensaje => mensaje.IDEnvioMensaje).ToList();

            int pendientes = await contexto.EnviosMensaje
                .AsNoTracking()
                .CountAsync(envio => ids.Contains(envio.ID)
                    && envio.IDEstadoEnvioMensaje == EstadoEnvioMensajeConstante.Pendiente);

            return pendientes == 0;
        }

        private async Task<MensajeSembrado> SembrarMensajeAsync(
            string tipoMensaje,
            string contenido,
            string? clave)
        {
            await using AsyncServiceScope alcance = Servicios.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DateTime fecha = DateTime.Now;
            DAOMensaje mensaje = new()
            {
                IDLineaConversacion = IDLineaConversacion,
                IDTipoMensaje = tipoMensaje,
                IDDireccionMensaje = "salida",
                TelefonoOrigen = Cuenta,
                TelefonoDestino = TelefonoUsuario,
                Contenido = contenido,
                FechaMensaje = fecha,
                FechaCreacion = fecha,
                FechaActualizacion = fecha
            };

            contexto.Mensajes.Add(mensaje);
            await contexto.SaveChangesAsync();

            if (clave is not null)
            {
                contexto.ArchivosMensaje.Add(new DAOArchivoMensaje
                {
                    IDMensaje = mensaje.ID,
                    IDTipoContenidoArchivo = "image/jpeg",
                    NombreArchivo = "foto.jpg",
                    TamanoBytes = 1024,
                    UbicacionArchivo = clave,
                    ProveedorAlmacenamiento = NombreProveedor,
                    IdentificadorExternoArchivo = "entrada:1",
                    FechaCreacion = fecha
                });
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

            return new MensajeSembrado(mensaje.ID, envio.ID);
        }

        private static async Task<(long IDConversacion, long IDLineaConversacion)>
            SembrarConversacionAsync(ServiceProvider servicios)
        {
            await using AsyncServiceScope alcance = servicios.CreateAsyncScope();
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

            // La ventana de WhatsApp debe estar abierta: se siembra un mensaje
            // entrante reciente para que estas pruebas sigan enviando como antes.
            contexto.Mensajes.Add(new DAOMensaje
            {
                IDLineaConversacion = linea.ID,
                IDTipoMensaje = TipoMensajeConstante.Texto,
                IDDireccionMensaje = DireccionMensajeConstante.Entrada,
                TelefonoOrigen = TelefonoUsuario,
                TelefonoDestino = Cuenta,
                Contenido = "mensaje entrante de la prueba",
                FechaMensaje = fecha,
                FechaCreacion = fecha,
                FechaActualizacion = fecha
            });
            await contexto.SaveChangesAsync();

            return (conversacion.ID, linea.ID);
        }

        private static async Task EsperarAsync(
            Func<Task<bool>> condicion,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (await condicion())
                {
                    return;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }
    }

    private sealed record MensajeSembrado(long IDMensaje, long IDEnvioMensaje);

    private sealed record EnvioRegistrado(string TipoMensaje, string? UbicacionArchivo);

    private sealed class ComunicacionPrueba : IComunicacionMensajeriaAPI
    {
        private readonly List<EnvioRegistrado> envios = [];
        private int entradasEntregadas;

        public IReadOnlyList<EnvioRegistrado> Envios
        {
            get
            {
                lock (envios)
                {
                    return envios.ToList();
                }
            }
        }

        public async Task<DTORegistrarMensajeEntranteSolicitud> EsperarMensajeEntranteAsync(
            CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref entradasEntregadas) > 0)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            throw new InvalidOperationException("La prueba no espera mensajes entrantes.");
        }

        public Task<DTOResultadoEnvioMensaje> EnviarMensajeAsync(
            DTOEnvioMensajePendiente mensaje,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            lock (envios)
            {
                envios.Add(new EnvioRegistrado(
                    mensaje.Mensaje.TipoMensaje,
                    mensaje.Mensaje.Archivos.FirstOrDefault()?.UbicacionArchivo));
            }

            return Task.FromResult(new DTOResultadoEnvioMensaje
            {
                IDEnvioMensaje = mensaje.IDEnvioMensaje,
                Estado = EstadoEnvioMensajeConstante.Enviado
            });
        }
    }

    private sealed class ProveedorUrlPrueba : IProveedorUrlMultimedia
    {
        private int llamadas;

        public bool FallaSiempre { get; set; }

        public int FallosRestantes { get; set; }

        public int Llamadas => Volatile.Read(ref llamadas);

        public Task<UrlMultimedia> ObtenerUrlAsync(
            ReferenciaMultimedia referencia,
            CancellationToken cancellationToken)
        {
            int llamada = Interlocked.Increment(ref llamadas);
            bool falla = FallaSiempre || llamada <= FallosRestantes;

            return Task.FromResult(falla
                ? UrlMultimedia.NoDisponible("el archivo no esta disponible")
                : UrlMultimedia.Correcta(
                    $"https://cdn.ejemplo.test/{referencia.Clave}"));
        }
    }
}
