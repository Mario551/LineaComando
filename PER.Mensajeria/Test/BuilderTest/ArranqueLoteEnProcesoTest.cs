using System.Collections.Concurrent;
using BuilderTest.Infraestructura;
using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Servicio.Orquestador;

namespace BuilderTest;

/// <summary>
/// Arranque del host con un lote interrumpido en base: los procesamientos en_proceso deben
/// reconstruirse en un solo lote antes de atender el pendiente que llego despues.
/// </summary>
public class ArranqueLoteEnProcesoTest
{
    private static readonly TimeSpan TiempoEspera = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan InactividadEntrada = TimeSpan.FromMilliseconds(300);

    [SkippableFact]
    public async Task Arranque_LoteEnProcesoInterrumpido_DebeReconstruirseEnUnSoloLote()
    {
        MotorBaseDatosMigracion motor = MotorBaseDatosMigracion.PostgreSql;
        await using EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
            motor,
            "arranque_lote");
        ContextoConversacionPrueba contextoConversacion = new();
        ServiceCollection servicios = new();
        servicios.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddProvider(new LoggerProviderPrueba(new RegistroLoggerPrueba()));
        });
        servicios.AddSingleton(contextoConversacion);
        servicios.AddScoped<IContextoConversacionServicio>(_ => contextoConversacion);
        servicios.AgregarMensajeria(builder =>
        {
            builder
                .UsarPostgreSQL(esquema.ConnectionString, esquema.Esquema)
                .ConfigurarAgrupacionMensajesEntrada(new ConfiguracionAgrupacionMensajesEntrada
                {
                    TiempoInactividad = InactividadEntrada,
                    CantidadMaximaMensajesPorLote = 10
                })
                .AgregarWorkerOrquestador();
        });

        await using ServiceProvider proveedor = servicios.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true
            });
        (long idConversacion, long idLineaConversacion, long[] idsMensajes) =
            await SembrarConversacionAsync(proveedor);
        OrquestadorContextoWorker worker = proveedor
            .GetServices<IHostedService>()
            .OfType<OrquestadorContextoWorker>()
            .Single();
        using CancellationTokenSource timeout = new(TiempoEspera);

        try
        {
            await worker.StartAsync(timeout.Token);

            await contextoConversacion.DosLotesProcesados.Task.WaitAsync(timeout.Token);
            await EsperarEnviosAsync(proveedor, cantidad: 2, timeout.Token);

            IReadOnlyList<long>[] lotes = contextoConversacion.Lotes.ToArray();
            Assert.Equal(2, lotes.Length);
            Assert.Equal([idsMensajes[0], idsMensajes[1]], lotes[0]);
            Assert.Equal([idsMensajes[2]], lotes[1]);
            Assert.True(idConversacion > 0);
            Assert.True(idLineaConversacion > 0);
        }
        finally
        {
            using CancellationTokenSource timeoutApagado = new(TimeSpan.FromSeconds(10));
            await worker.StopAsync(timeoutApagado.Token);
        }
    }

    private static async Task<(long IDConversacion, long IDLineaConversacion, long[] IDsMensajes)>
        SembrarConversacionAsync(IServiceProvider proveedor)
    {
        using IServiceScope alcance = proveedor.CreateScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAOCanalComunicacion canal = await contexto.CanalesComunicacion.SingleAsync(
            canalActual => canalActual.Canal == "whatsapp");
        DateTime fecha = DateTime.Now;
        DAOCuentaCanal cuenta = new()
        {
            IDCanalComunicacion = canal.ID,
            Cuenta = $"cuenta_arranque_{Guid.NewGuid():N}",
            Descripcion = "cuenta de arranque",
            Activa = true
        };
        contexto.CuentasCanal.Add(cuenta);
        await contexto.SaveChangesAsync();

        DAOConversacion conversacion = new()
        {
            IDCuentaCanal = cuenta.ID,
            FechaCreacion = fecha,
            FechaActualizacion = fecha
        };
        contexto.Conversaciones.Add(conversacion);
        await contexto.SaveChangesAsync();

        DAOLineaConversacion linea = new()
        {
            IDConversacion = conversacion.ID,
            FechaInicio = fecha,
            FechaUltimaActividad = fecha,
            Activa = true
        };
        contexto.LineasConversacion.Add(linea);
        await contexto.SaveChangesAsync();

        DAOParticipanteConversacion participante = new()
        {
            IDTipoParticipanteConversacion = "telefono",
            IdentificadorParticipante = "3001234567"
        };
        contexto.ParticipantesConversacion.Add(participante);
        await contexto.SaveChangesAsync();
        contexto.ConversacionesParticipantes.Add(new DAOConversacionParticipante
        {
            IDConversacion = conversacion.ID,
            IDParticipanteConversacion = participante.ID,
            FechaUnion = fecha,
            Activo = true
        });
        await contexto.SaveChangesAsync();

        (DAOMensaje Mensaje, DAOProcesamientoInternoMensaje Procesamiento)[] procesamientos =
        [
            await CrearMensajeYProcesamientoAsync(contexto, linea.ID, fecha, "en_proceso"),
            await CrearMensajeYProcesamientoAsync(
                contexto,
                linea.ID,
                fecha.AddSeconds(1),
                "en_proceso"),
            await CrearMensajeYProcesamientoAsync(
                contexto,
                linea.ID,
                fecha.AddSeconds(2),
                "pendiente")
        ];

        return (
            conversacion.ID,
            linea.ID,
            procesamientos.Select(item => item.Mensaje.ID).ToArray());
    }

    private static async Task<(DAOMensaje Mensaje, DAOProcesamientoInternoMensaje Procesamiento)>
        CrearMensajeYProcesamientoAsync(
            MensajeriaContextoDB contexto,
            long idLineaConversacion,
            DateTime fecha,
            string estado)
    {
        DAOMensaje mensaje = new()
        {
            IDLineaConversacion = idLineaConversacion,
            IDTipoMensaje = "texto",
            IDDireccionMensaje = "entrada",
            TelefonoOrigen = "3001234567",
            TelefonoDestino = "6011234567",
            Contenido = $"mensaje {fecha:O}",
            IdentificadorExternoMensaje = $"externo_{Guid.NewGuid():N}",
            FechaMensaje = fecha,
            FechaCreacion = fecha,
            FechaActualizacion = fecha
        };
        contexto.Mensajes.Add(mensaje);
        await contexto.SaveChangesAsync();

        DAOProcesamientoInternoMensaje procesamiento = new()
        {
            IDMensaje = mensaje.ID,
            IDTipoProcesamientoInternoMensaje = "orquestar_entrada",
            IDEstadoProcesamientoInternoMensaje = estado,
            Intentos = 0,
            FechaCreacion = fecha
        };
        contexto.ProcesamientosInternosMensaje.Add(procesamiento);
        await contexto.SaveChangesAsync();

        return (mensaje, procesamiento);
    }

    private static async Task EsperarEnviosAsync(
        IServiceProvider proveedor,
        int cantidad,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            using IServiceScope alcance = proveedor.CreateScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            int envios = await contexto.Mensajes
                .AsNoTracking()
                .CountAsync(
                    mensaje => mensaje.IDDireccionMensaje == "salida",
                    cancellationToken);

            if (envios >= cantidad)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
        }

        throw new OperationCanceledException(cancellationToken);
    }

    private sealed class ContextoConversacionPrueba : IContextoConversacionServicio
    {
        private int llamadas;

        public ConcurrentQueue<IReadOnlyList<long>> Lotes { get; } = new();

        public TaskCompletionSource<bool> DosLotesProcesados { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ResultadoContextoConversacion> ResolverAsync(
            SolicitudContextoConversacion solicitud,
            CancellationToken cancellationToken)
        {
            Lotes.Enqueue(solicitud.MensajesEntrantes
                .Select(mensaje => mensaje.IDMensaje)
                .ToList());
            int numeroLlamada = Interlocked.Increment(ref llamadas);

            if (numeroLlamada == 2)
            {
                DosLotesProcesados.TrySetResult(true);
            }

            return Task.FromResult(new ResultadoContextoConversacion
            {
                TipoResultado = ResultadoContextoConversacionTipo.ConSalidas,
                MensajesSalientes =
                [
                    new MensajeSalienteContexto
                    {
                        TipoMensaje = "texto",
                        TelefonoOrigen = solicitud.TelefonoDestino,
                        TelefonoDestino = solicitud.TelefonoOrigen,
                        Contenido = $"respuesta {numeroLlamada}",
                        FechaMensaje = DateTime.Now
                    }
                ]
            });
        }
    }
}
