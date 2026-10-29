using BuilderTest.Infraestructura;
using Microsoft.Extensions.DependencyInjection;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;

namespace BuilderTest;

public class NotificacionAdministradorWorkerTest
{
    [SkippableTheory]
    [MemberData(
        nameof(EscenarioNotificacionPrueba.Motores),
        MemberType = typeof(EscenarioNotificacionPrueba))]
    public async Task WorkerNotificacion_Entregada_DebeMarcarEnviada(
        MotorBaseDatosMigracion motor)
    {
        PasarelaEspia pasarela = new();
        await using EscenarioNotificacionPrueba escenario =
            await EscenarioNotificacionPrueba.CrearAsync(motor, pasarela);
        DateTime fechaCreacion = new(2026, 10, 29, 10, 0, 0, DateTimeKind.Unspecified);
        long id = await escenario.RegistrarAsync(
            TipoNotificacionAdministradorConstante.MensajeNoSoportado,
            "Mensaje no soportado",
            fechaCreacion,
            [
                new DatoNotificacionAdministrador("tipoMensaje", "audio"),
                new DatoNotificacionAdministrador("motivo", "sin soporte")
            ]);

        NotificacionAdministradorWorker worker = escenario.CrearWorker();
        int procesadas = await worker.EjecutarCicloAsync(CancellationToken.None);

        Assert.Equal(1, procesadas);
        NotificacionAdministrador recibida = Assert.Single(pasarela.Recibidas);
        Assert.Equal(id, recibida.ID);
        Assert.Equal(
            TipoNotificacionAdministradorConstante.MensajeNoSoportado,
            recibida.Tipo);
        Assert.Equal("Mensaje no soportado", recibida.Resumen);
        Assert.Equal(fechaCreacion, recibida.FechaCreacion);
        Assert.Null(recibida.IDConversacion);
        Assert.Null(recibida.IDMensaje);
        Assert.Equal(
            ["tipoMensaje", "motivo"],
            recibida.Datos.Select(dato => dato.Clave));
        Assert.Equal(
            ["audio", "sin soporte"],
            recibida.Datos.Select(dato => dato.Valor));

        DAONotificacionAdministrador guardada = await escenario.ObtenerAsync(id);
        Assert.Equal(EstadoNotificacionAdministradorConstante.Enviada, guardada.IDEstadoNotificacionAdministrador);
        Assert.NotNull(guardada.FechaEnvio);
        Assert.Equal(escenario.Reloj.Ahora.UtcDateTime.Ticks, guardada.FechaEnvio.Value.Ticks);
        Assert.Equal(0, guardada.Intentos);
        Assert.Null(guardada.UltimoError);
    }

    [SkippableTheory]
    [MemberData(
        nameof(EscenarioNotificacionPrueba.Motores),
        MemberType = typeof(EscenarioNotificacionPrueba))]
    public async Task WorkerNotificacion_PasarelaFalla_DebeReintentarYQuedarFallida(
        MotorBaseDatosMigracion motor)
    {
        PasarelaEspia pasarela = new()
        {
            SiempreFalla = true,
            Excepcion = new InvalidOperationException("fallo de pasarela")
        };
        await using EscenarioNotificacionPrueba escenario =
            await EscenarioNotificacionPrueba.CrearAsync(motor, pasarela);
        long id = await escenario.RegistrarAsync(
            TipoNotificacionAdministradorConstante.MensajeNoSoportado,
            "Mensaje no soportado",
            new DateTime(2026, 10, 29, 10, 0, 0, DateTimeKind.Unspecified),
            []);
        NotificacionAdministradorWorker worker = escenario.CrearWorker();

        for (int ciclo = 0; ciclo < 6; ciclo++)
        {
            await worker.EjecutarCicloAsync(CancellationToken.None);
        }

        Assert.Equal(5, pasarela.Llamadas);

        DAONotificacionAdministrador guardada = await escenario.ObtenerAsync(id);
        Assert.Equal(EstadoNotificacionAdministradorConstante.Fallida, guardada.IDEstadoNotificacionAdministrador);
        Assert.Equal(5, guardada.Intentos);
        Assert.NotNull(guardada.UltimoError);
        Assert.Contains("fallo de pasarela", guardada.UltimoError, StringComparison.Ordinal);
        Assert.True(guardada.UltimoError.Length <= NotificacionAdministradorWorker.LongitudMaximaError);
        Assert.Null(guardada.FechaEnvio);
    }

    [SkippableTheory]
    [MemberData(
        nameof(EscenarioNotificacionPrueba.Motores),
        MemberType = typeof(EscenarioNotificacionPrueba))]
    public async Task WorkerNotificacion_FallaUnaVez_DebeEntregarAlSegundoIntento(
        MotorBaseDatosMigracion motor)
    {
        PasarelaEspia pasarela = new()
        {
            FallosRestantes = 1,
            Excepcion = new InvalidOperationException("fallo temporal")
        };
        await using EscenarioNotificacionPrueba escenario =
            await EscenarioNotificacionPrueba.CrearAsync(motor, pasarela);
        long id = await escenario.RegistrarAsync(
            TipoNotificacionAdministradorConstante.MensajeNoSoportado,
            "Mensaje no soportado",
            new DateTime(2026, 10, 29, 10, 0, 0, DateTimeKind.Unspecified),
            []);
        NotificacionAdministradorWorker worker = escenario.CrearWorker();

        await worker.EjecutarCicloAsync(CancellationToken.None);
        await worker.EjecutarCicloAsync(CancellationToken.None);

        Assert.Equal(2, pasarela.Llamadas);

        DAONotificacionAdministrador guardada = await escenario.ObtenerAsync(id);
        Assert.Equal(EstadoNotificacionAdministradorConstante.Enviada, guardada.IDEstadoNotificacionAdministrador);
        Assert.Equal(1, guardada.Intentos);
        Assert.Null(guardada.UltimoError);
        Assert.NotNull(guardada.FechaEnvio);
    }

    [SkippableTheory]
    [MemberData(
        nameof(EscenarioNotificacionPrueba.Motores),
        MemberType = typeof(EscenarioNotificacionPrueba))]
    public async Task WorkerNotificacion_EnProcesoAlArrancar_DebeRecuperarse(
        MotorBaseDatosMigracion motor)
    {
        PasarelaEspia pasarela = new();
        await using EscenarioNotificacionPrueba escenario =
            await EscenarioNotificacionPrueba.CrearAsync(motor, pasarela);
        long id = await escenario.RegistrarAsync(
            TipoNotificacionAdministradorConstante.MensajeNoSoportado,
            "Mensaje no soportado",
            new DateTime(2026, 10, 29, 10, 0, 0, DateTimeKind.Unspecified),
            []);
        await escenario.CambiarEstadoAsync(
            id,
            EstadoNotificacionAdministradorConstante.EnProceso);
        NotificacionAdministradorWorker worker = escenario.CrearWorker();

        int recuperadas = await worker.RecuperarEnProcesoAsync(CancellationToken.None);
        await worker.EjecutarCicloAsync(CancellationToken.None);

        Assert.Equal(1, recuperadas);
        Assert.Single(pasarela.Recibidas);

        DAONotificacionAdministrador guardada = await escenario.ObtenerAsync(id);
        Assert.Equal(EstadoNotificacionAdministradorConstante.Enviada, guardada.IDEstadoNotificacionAdministrador);
        Assert.NotNull(guardada.FechaEnvio);
    }

    private sealed class PasarelaEspia : IPasarelaNotificacionAdministrador
    {
        private readonly List<NotificacionAdministrador> recibidas = [];
        private int llamadas;

        public bool SiempreFalla { get; init; }

        public int FallosRestantes { get; set; }

        public Exception? Excepcion { get; init; }

        public int Llamadas => Volatile.Read(ref llamadas);

        public IReadOnlyList<NotificacionAdministrador> Recibidas
        {
            get
            {
                lock (recibidas)
                {
                    return recibidas.ToList();
                }
            }
        }

        public Task EnviarAsync(
            NotificacionAdministrador notificacion,
            CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Interlocked.Increment(ref llamadas);

            lock (recibidas)
            {
                recibidas.Add(notificacion);
            }

            bool falla = SiempreFalla;
            if (FallosRestantes > 0)
            {
                FallosRestantes--;
                falla = true;
            }

            if (falla)
            {
                throw Excepcion
                    ?? new InvalidOperationException("fallo de pasarela");
            }

            return Task.CompletedTask;
        }
    }
}
