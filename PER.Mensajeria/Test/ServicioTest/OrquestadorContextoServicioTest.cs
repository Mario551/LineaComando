using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.OrquestarMensajeContexto;
using PER.Mensajeria.Aplicacion.RenovarLineaContexto;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Entrada;
using PER.Mensajeria.Servicio.Orquestador;
using ServicioTest.Infraestructura;

namespace ServicioTest;

public class OrquestadorContextoServicioTest
{
    private static readonly TimeSpan TiempoEspera = TimeSpan.FromSeconds(3);

    [Fact]
    public async Task EncolarAsync_MismaConversacion_DebeProcesarEnOrdenFifo()
    {
        await using EscenarioOrquestadorPrueba escenario = new();
        ConcurrentQueue<long> orden = new();
        TaskCompletionSource<bool> primerMensajeIniciado = CrearFuente();
        TaskCompletionSource<bool> liberarPrimerMensaje = CrearFuente();
        TaskCompletionSource<bool> segundoMensajeFinalizado = CrearFuente();

        escenario.Control.EjecutarOrquestacionAsync = async (idProcesamiento, cancellationToken) =>
        {
            orden.Enqueue(idProcesamiento);

            if (idProcesamiento == 1)
            {
                primerMensajeIniciado.TrySetResult(true);
                await liberarPrimerMensaje.Task.WaitAsync(cancellationToken);
            }
            else
            {
                segundoMensajeFinalizado.TrySetResult(true);
            }

            return ResultadoOrquestarMensajeContexto.Procesado();
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await primerMensajeIniciado.Task.WaitAsync(TiempoEspera);
        await escenario.Servicio.EncolarAsync(CrearEvento(2, 10), CancellationToken.None);

        Assert.False(segundoMensajeFinalizado.Task.IsCompleted);

        liberarPrimerMensaje.TrySetResult(true);
        await segundoMensajeFinalizado.Task.WaitAsync(TiempoEspera);

        Assert.Equal([1L, 2L], orden.ToArray());
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarAsync_ConversacionesDistintas_DebeProcesarEnParalelo()
    {
        await using EscenarioOrquestadorPrueba escenario = new();
        TaskCompletionSource<bool> dosConversacionesActivas = CrearFuente();
        TaskCompletionSource<bool> liberarConversaciones = CrearFuente();
        TaskCompletionSource<bool> dosConversacionesFinalizadas = CrearFuente();
        int conversacionesActivas = 0;
        int maximoConversacionesActivas = 0;
        int conversacionesFinalizadas = 0;

        escenario.Control.EjecutarOrquestacionAsync = async (_, cancellationToken) =>
        {
            int cantidadActiva = Interlocked.Increment(ref conversacionesActivas);
            ActualizarMaximo(ref maximoConversacionesActivas, cantidadActiva);

            if (cantidadActiva == 2)
            {
                dosConversacionesActivas.TrySetResult(true);
            }

            await liberarConversaciones.Task.WaitAsync(cancellationToken);
            Interlocked.Decrement(ref conversacionesActivas);

            if (Interlocked.Increment(ref conversacionesFinalizadas) == 2)
            {
                dosConversacionesFinalizadas.TrySetResult(true);
            }

            return ResultadoOrquestarMensajeContexto.Procesado();
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await escenario.Servicio.EncolarAsync(CrearEvento(2, 20), CancellationToken.None);

        await dosConversacionesActivas.Task.WaitAsync(TiempoEspera);
        Assert.Equal(2, maximoConversacionesActivas);

        liberarConversaciones.TrySetResult(true);
        await dosConversacionesFinalizadas.Task.WaitAsync(TiempoEspera);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarAsync_SuperaMaximoGlobal_DebeEsperarCupoSinSuperarLimite()
    {
        await using EscenarioOrquestadorPrueba escenario = new(maximoConversacionesConcurrentes: 2);
        TaskCompletionSource<bool> dosConversacionesActivas = CrearFuente();
        TaskCompletionSource<bool> liberarConversaciones = CrearFuente();
        TaskCompletionSource<bool> tresConversacionesFinalizadas = CrearFuente();
        int conversacionesIniciadas = 0;
        int conversacionesActivas = 0;
        int maximoConversacionesActivas = 0;
        int conversacionesFinalizadas = 0;

        escenario.Control.EjecutarOrquestacionAsync = async (_, cancellationToken) =>
        {
            Interlocked.Increment(ref conversacionesIniciadas);
            int cantidadActiva = Interlocked.Increment(ref conversacionesActivas);
            ActualizarMaximo(ref maximoConversacionesActivas, cantidadActiva);

            if (cantidadActiva == 2)
            {
                dosConversacionesActivas.TrySetResult(true);
            }

            await liberarConversaciones.Task.WaitAsync(cancellationToken);
            Interlocked.Decrement(ref conversacionesActivas);

            if (Interlocked.Increment(ref conversacionesFinalizadas) == 3)
            {
                tresConversacionesFinalizadas.TrySetResult(true);
            }

            return ResultadoOrquestarMensajeContexto.Procesado();
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await escenario.Servicio.EncolarAsync(CrearEvento(2, 20), CancellationToken.None);
        await escenario.Servicio.EncolarAsync(CrearEvento(3, 30), CancellationToken.None);

        await dosConversacionesActivas.Task.WaitAsync(TiempoEspera);

        Assert.Equal(2, Volatile.Read(ref conversacionesIniciadas));
        Assert.Equal(2, maximoConversacionesActivas);

        liberarConversaciones.TrySetResult(true);
        await tresConversacionesFinalizadas.Task.WaitAsync(TiempoEspera);

        Assert.Equal(3, conversacionesFinalizadas);
        Assert.Equal(2, maximoConversacionesActivas);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarAsync_ProcesamientoSigueActivo_DebeRetornarAlAceptarEvento()
    {
        await using EscenarioOrquestadorPrueba escenario = new();
        TaskCompletionSource<bool> procesamientoIniciado = CrearFuente();
        TaskCompletionSource<bool> liberarProcesamiento = CrearFuente();
        TaskCompletionSource<bool> procesamientoFinalizado = CrearFuente();

        escenario.Control.EjecutarOrquestacionAsync = async (_, cancellationToken) =>
        {
            procesamientoIniciado.TrySetResult(true);
            await liberarProcesamiento.Task.WaitAsync(cancellationToken);
            procesamientoFinalizado.TrySetResult(true);
            return ResultadoOrquestarMensajeContexto.Procesado();
        };

        Task encolado = escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);

        Assert.True(encolado.IsCompletedSuccessfully);
        await procesamientoIniciado.Task.WaitAsync(TiempoEspera);
        Assert.False(procesamientoFinalizado.Task.IsCompleted);

        liberarProcesamiento.TrySetResult(true);
        await procesamientoFinalizado.Task.WaitAsync(TiempoEspera);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarAsync_MensajesDuranteInactividad_DebeReiniciarEsperaYProcesarUnLote()
    {
        TimeSpan tiempoInactividad = TimeSpan.FromMilliseconds(150);
        await using EscenarioOrquestadorPrueba escenario = new(
            tiempoInactividad: tiempoInactividad,
            cantidadMaximaMensajesPorLote: 10);
        TaskCompletionSource<IReadOnlyList<long>> loteProcesado = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        escenario.Control.EjecutarLoteOrquestacionAsync = (idsProcesamientos, _) =>
        {
            loteProcesado.TrySetResult(idsProcesamientos);
            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await Task.Delay(TimeSpan.FromMilliseconds(80));
        await escenario.Servicio.EncolarAsync(CrearEvento(2, 10), CancellationToken.None);
        await Task.Delay(TimeSpan.FromMilliseconds(80));

        Assert.False(loteProcesado.Task.IsCompleted);

        IReadOnlyList<long> idsProcesamientos = await loteProcesado.Task.WaitAsync(TiempoEspera);

        Assert.Equal([1L, 2L], idsProcesamientos);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarAsync_AlcanzarMaximoMensajes_DebeProcesarLoteSinEsperarInactividad()
    {
        await using EscenarioOrquestadorPrueba escenario = new(
            tiempoInactividad: TimeSpan.FromSeconds(10),
            cantidadMaximaMensajesPorLote: 2);
        TaskCompletionSource<IReadOnlyList<long>> loteProcesado = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        escenario.Control.EjecutarLoteOrquestacionAsync = (idsProcesamientos, _) =>
        {
            loteProcesado.TrySetResult(idsProcesamientos);
            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await Task.Delay(TimeSpan.FromMilliseconds(50));
        Assert.False(loteProcesado.Task.IsCompleted);

        await escenario.Servicio.EncolarAsync(CrearEvento(2, 10), CancellationToken.None);
        IReadOnlyList<long> idsProcesamientos = await loteProcesado.Task.WaitAsync(TiempoEspera);

        Assert.Equal([1L, 2L], idsProcesamientos);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarAsync_InactividadCumplidaDuranteLoteAnterior_DebeProcesarSiguienteSinNuevoDelay()
    {
        TimeSpan tiempoInactividad = TimeSpan.FromSeconds(2);
        await using EscenarioOrquestadorPrueba escenario = new(
            tiempoInactividad: tiempoInactividad,
            cantidadMaximaMensajesPorLote: 2);
        TaskCompletionSource<bool> primerLoteIniciado = CrearFuente();
        TaskCompletionSource<bool> liberarPrimerLote = CrearFuente();
        TaskCompletionSource<IReadOnlyList<long>> segundoLoteProcesado = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        int lotesProcesados = 0;
        escenario.Control.EjecutarLoteOrquestacionAsync = async (idsProcesamientos, cancellationToken) =>
        {
            if (Interlocked.Increment(ref lotesProcesados) == 1)
            {
                primerLoteIniciado.TrySetResult(true);
                await liberarPrimerLote.Task.WaitAsync(cancellationToken);
            }
            else
            {
                segundoLoteProcesado.TrySetResult(idsProcesamientos);
            }

            return ResultadoOrquestarMensajeContexto.Procesado();
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await escenario.Servicio.EncolarAsync(CrearEvento(2, 10), CancellationToken.None);
        await primerLoteIniciado.Task.WaitAsync(TiempoEspera);
        await escenario.Servicio.EncolarAsync(CrearEvento(3, 10), CancellationToken.None);
        await Task.Delay(tiempoInactividad + TimeSpan.FromMilliseconds(100));

        liberarPrimerLote.TrySetResult(true);
        IReadOnlyList<long> idsProcesamientos = await segundoLoteProcesado.Task.WaitAsync(
            TimeSpan.FromMilliseconds(500));

        Assert.Equal([3L], idsProcesamientos);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarAsync_EventosRehidratadosEnProceso_DebeReconstruirLoteSinEsperar()
    {
        await using EscenarioOrquestadorPrueba escenario = new(
            tiempoInactividad: TimeSpan.FromSeconds(10),
            cantidadMaximaMensajesPorLote: 1);
        TaskCompletionSource<IReadOnlyList<long>> loteProcesado = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        escenario.Control.EjecutarLoteOrquestacionAsync = (idsProcesamientos, _) =>
        {
            loteProcesado.TrySetResult(idsProcesamientos);
            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };

        await escenario.Servicio.EncolarRehidratadosAsync(
            [CrearEvento(1, 10, "en_proceso"), CrearEvento(2, 10, "en_proceso")],
            CancellationToken.None);

        IReadOnlyList<long> idsProcesamientos = await loteProcesado.Task.WaitAsync(TiempoEspera);

        Assert.Equal([1L, 2L], idsProcesamientos);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarRehidratados_EnProceso_DebeFormarUnLoteSinEsperar()
    {
        await using EscenarioOrquestadorPrueba escenario = new(
            tiempoInactividad: TimeSpan.FromSeconds(10),
            cantidadMaximaMensajesPorLote: 1);
        TaskCompletionSource<IReadOnlyList<long>> loteProcesado = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        escenario.Control.EjecutarLoteOrquestacionAsync = (idsProcesamientos, _) =>
        {
            loteProcesado.TrySetResult(idsProcesamientos);
            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };
        DateTime fecha = DateTime.UtcNow;

        await escenario.Servicio.EncolarRehidratadosAsync(
            [
                CrearEvento(1, 10, "en_proceso", fecha),
                CrearEvento(2, 10, "en_proceso", fecha.AddMilliseconds(1))
            ],
            CancellationToken.None);

        IReadOnlyList<long> idsProcesamientos = await loteProcesado.Task.WaitAsync(TiempoEspera);

        Assert.Equal([1L, 2L], idsProcesamientos);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarRehidratados_EnProcesoYPendiente_DebeFormarDosLotesEnOrden()
    {
        await using EscenarioOrquestadorPrueba escenario = new(
            tiempoInactividad: TimeSpan.FromMilliseconds(200),
            cantidadMaximaMensajesPorLote: 10);
        ConcurrentQueue<IReadOnlyList<long>> lotes = new();
        TaskCompletionSource<bool> segundoLoteProcesado = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        escenario.Control.EjecutarLoteOrquestacionAsync = (idsProcesamientos, _) =>
        {
            lotes.Enqueue(idsProcesamientos);

            if (lotes.Count == 2)
            {
                segundoLoteProcesado.TrySetResult(true);
            }

            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };
        DateTime fecha = DateTime.UtcNow;

        await escenario.Servicio.EncolarRehidratadosAsync(
            [
                CrearEvento(1, 10, "en_proceso", fecha),
                CrearEvento(2, 10, "en_proceso", fecha.AddMilliseconds(1)),
                CrearEvento(3, 10, "pendiente", fecha.AddMilliseconds(2))
            ],
            CancellationToken.None);

        await segundoLoteProcesado.Task.WaitAsync(TiempoEspera);

        Assert.Collection(
            lotes.ToArray(),
            primero => Assert.Equal([1L, 2L], primero),
            segundo => Assert.Equal([3L], segundo));
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarRehidratados_VariasConversaciones_NoDebeMezclarlas()
    {
        await using EscenarioOrquestadorPrueba escenario = new(
            tiempoInactividad: TimeSpan.FromSeconds(10),
            cantidadMaximaMensajesPorLote: 10);
        ConcurrentDictionary<long, IReadOnlyList<long>> lotesPorConversacion = new();
        TaskCompletionSource<bool> dosLotesProcesados = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        escenario.Control.EjecutarLoteOrquestacionAsync = (idsProcesamientos, _) =>
        {
            long idConversacion = idsProcesamientos.All(id => id <= 2) ? 10 : 20;
            lotesPorConversacion[idConversacion] = idsProcesamientos;

            if (lotesPorConversacion.Count == 2)
            {
                dosLotesProcesados.TrySetResult(true);
            }

            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };
        DateTime fecha = DateTime.UtcNow;

        await escenario.Servicio.EncolarRehidratadosAsync(
            [
                CrearEvento(1, 10, "en_proceso", fecha),
                CrearEvento(3, 20, "en_proceso", fecha.AddMilliseconds(1)),
                CrearEvento(2, 10, "en_proceso", fecha.AddMilliseconds(2))
            ],
            CancellationToken.None);

        await dosLotesProcesados.Task.WaitAsync(TiempoEspera);

        Assert.Equal([1L, 2L], lotesPorConversacion[10]);
        Assert.Equal([3L], lotesPorConversacion[20]);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarRehidratados_DesordenadosDebeRespetarOrdenDeLlegada()
    {
        await using EscenarioOrquestadorPrueba escenario = new(
            tiempoInactividad: TimeSpan.FromSeconds(10),
            cantidadMaximaMensajesPorLote: 10);
        TaskCompletionSource<IReadOnlyList<long>> loteProcesado = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        escenario.Control.EjecutarLoteOrquestacionAsync = (idsProcesamientos, _) =>
        {
            loteProcesado.TrySetResult(idsProcesamientos);
            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };
        DateTime fecha = DateTime.UtcNow;
        EventoMensajeriaEntrada primero = CrearEvento(1, 10, "en_proceso", fecha);
        EventoMensajeriaEntrada segundo = CrearEvento(
            2,
            10,
            "en_proceso",
            fecha.AddMilliseconds(1));

        // Se entregan al reves de como llegaron a la base: el servicio debe restaurar el
        // orden cronologico (fecha de creacion del procesamiento y, luego, su ID).
        await escenario.Servicio.EncolarRehidratadosAsync(
            [segundo, primero],
            CancellationToken.None);

        IReadOnlyList<long> idsProcesamientos = await loteProcesado.Task.WaitAsync(TiempoEspera);

        Assert.Equal([1L, 2L], idsProcesamientos);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarAsync_EventoDuplicadoActivoOPendiente_DebeProcesarloUnaSolaVez()
    {
        await using EscenarioOrquestadorPrueba escenario = new();
        ConcurrentQueue<long> procesamientos = new();
        TaskCompletionSource<bool> primerMensajeIniciado = CrearFuente();
        TaskCompletionSource<bool> liberarPrimerMensaje = CrearFuente();
        TaskCompletionSource<bool> segundoMensajeFinalizado = CrearFuente();

        escenario.Control.EjecutarOrquestacionAsync = async (idProcesamiento, cancellationToken) =>
        {
            procesamientos.Enqueue(idProcesamiento);

            if (idProcesamiento == 1)
            {
                primerMensajeIniciado.TrySetResult(true);
                await liberarPrimerMensaje.Task.WaitAsync(cancellationToken);
            }
            else
            {
                segundoMensajeFinalizado.TrySetResult(true);
            }

            return ResultadoOrquestarMensajeContexto.Procesado();
        };

        EventoMensajeriaEntrada eventoActivo = CrearEvento(1, 10);
        EventoMensajeriaEntrada eventoPendiente = CrearEvento(2, 10);

        await escenario.Servicio.EncolarAsync(eventoActivo, CancellationToken.None);
        await primerMensajeIniciado.Task.WaitAsync(TiempoEspera);
        await escenario.Servicio.EncolarAsync(eventoActivo, CancellationToken.None);
        await escenario.Servicio.EncolarAsync(eventoPendiente, CancellationToken.None);
        await escenario.Servicio.EncolarAsync(eventoPendiente, CancellationToken.None);

        liberarPrimerMensaje.TrySetResult(true);
        await segundoMensajeFinalizado.Task.WaitAsync(TiempoEspera);

        Assert.Equal([1L, 2L], procesamientos.ToArray());
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarAsync_UnMensajeFalla_DebeContinuarConElSiguiente()
    {
        await using EscenarioOrquestadorPrueba escenario = new();
        ConcurrentQueue<long> procesamientos = new();
        TaskCompletionSource<bool> segundoMensajeFinalizado = CrearFuente();

        escenario.Control.EjecutarOrquestacionAsync = (idProcesamiento, _) =>
        {
            procesamientos.Enqueue(idProcesamiento);

            if (idProcesamiento == 1)
            {
                throw new InvalidOperationException("Fallo controlado de A1.");
            }

            segundoMensajeFinalizado.TrySetResult(true);
            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await escenario.Servicio.EncolarAsync(CrearEvento(2, 10), CancellationToken.None);

        await segundoMensajeFinalizado.Task.WaitAsync(TiempoEspera);

        Assert.Equal([1L, 2L], procesamientos.ToArray());
        escenario.RegistroLogger.AssertContieneError("Fallo controlado de A1");
    }

    [Fact]
    public async Task EncolarAsync_A1RequiereRenovacion_DebeReintentarA1AntesDeProcesarA2()
    {
        await using EscenarioOrquestadorPrueba escenario = new();
        ConcurrentQueue<string> operaciones = new();
        TaskCompletionSource<bool> primerIntentoA1Iniciado = CrearFuente();
        TaskCompletionSource<bool> permitirRenovacionA1 = CrearFuente();
        TaskCompletionSource<bool> a2Finalizado = CrearFuente();
        int intentosA1 = 0;
        ResultadoCompactacionIntencionContexto compactacion = CrearCompactacion();

        escenario.Control.EjecutarOrquestacionAsync = async (idProcesamiento, cancellationToken) =>
        {
            operaciones.Enqueue($"orquestar:{idProcesamiento}");

            if (idProcesamiento == 1 && Interlocked.Increment(ref intentosA1) == 1)
            {
                primerIntentoA1Iniciado.TrySetResult(true);
                await permitirRenovacionA1.Task.WaitAsync(cancellationToken);
                return ResultadoOrquestarMensajeContexto.RenovarLinea(
                    compactacion,
                    idMensaje: 10,
                    idsMensajes: [10],
                    idsProcesamientosInternosMensaje: [1],
                    idConversacion: 10,
                    idLineaConversacion: 100);
            }

            if (idProcesamiento == 2)
            {
                a2Finalizado.TrySetResult(true);
            }

            return ResultadoOrquestarMensajeContexto.Procesado();
        };
        escenario.Control.EjecutarRenovacionAsync = (solicitud, _) =>
        {
            operaciones.Enqueue($"renovar:{solicitud.IDProcesamientoInternoMensaje}");
            return Task.FromResult(new ResultadoRenovarLineaContexto
            {
                IDCompactacionContexto = 50,
                IDLineaConversacion = 60,
                IDMensaje = solicitud.IDMensaje,
                IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
                IDConversacion = solicitud.IDConversacion
            });
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await primerIntentoA1Iniciado.Task.WaitAsync(TiempoEspera);
        await escenario.Servicio.EncolarAsync(CrearEvento(2, 10), CancellationToken.None);

        permitirRenovacionA1.TrySetResult(true);
        await a2Finalizado.Task.WaitAsync(TiempoEspera);

        Assert.Equal(
            ["orquestar:1", "renovar:1", "orquestar:1", "orquestar:2"],
            operaciones.ToArray());
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task EncolarAsync_RenovacionesConsecutivasSinFin_DebeDetenerseEnTopeMaximoYProcesarSiguienteLote()
    {
        await using EscenarioOrquestadorPrueba escenario = new();
        TaskCompletionSource<bool> a2Finalizado = CrearFuente();
        int intentosA1 = 0;
        int renovaciones = 0;
        ResultadoCompactacionIntencionContexto compactacion = CrearCompactacion();

        escenario.Control.EjecutarOrquestacionAsync = (idProcesamiento, _) =>
        {
            if (idProcesamiento == 1)
            {
                if (Interlocked.Increment(ref intentosA1) <= 10)
                {
                    return Task.FromResult(ResultadoOrquestarMensajeContexto.RenovarLinea(
                        compactacion,
                        idMensaje: 10,
                        idsMensajes: [10],
                        idsProcesamientosInternosMensaje: [1],
                        idConversacion: 10,
                        idLineaConversacion: 100));
                }

                return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
            }

            if (idProcesamiento == 2)
            {
                a2Finalizado.TrySetResult(true);
            }

            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };
        escenario.Control.EjecutarRenovacionAsync = (solicitud, _) =>
        {
            Interlocked.Increment(ref renovaciones);
            return Task.FromResult(new ResultadoRenovarLineaContexto
            {
                IDCompactacionContexto = 50,
                IDLineaConversacion = 60,
                IDMensaje = solicitud.IDMensaje,
                IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
                IDConversacion = solicitud.IDConversacion
            });
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await escenario.Servicio.EncolarAsync(CrearEvento(2, 10), CancellationToken.None);
        await a2Finalizado.Task.WaitAsync(TiempoEspera);

        Assert.Equal(3, renovaciones);
        escenario.RegistroLogger.AssertContieneError("renovaciones consecutivas");
    }

    [Fact]
    public async Task EncolarAsync_RenovacionesConsecutivasSinFin_DebeMarcarLoteEnErrorAntesDeDetenerse()
    {
        await using EscenarioOrquestadorPrueba escenario = new();
        TaskCompletionSource<bool> a2Finalizado = CrearFuente();
        int intentosA1 = 0;
        int renovaciones = 0;
        ConcurrentQueue<(IReadOnlyList<long> IDs, string Error)> lotesMarcadosError = new();
        ResultadoCompactacionIntencionContexto compactacion = CrearCompactacion();

        escenario.Control.MarcarErroresLoteAsync = (idsProcesamientos, error, _) =>
        {
            lotesMarcadosError.Enqueue((idsProcesamientos, error));
            return Task.CompletedTask;
        };
        escenario.Control.EjecutarOrquestacionAsync = (idProcesamiento, _) =>
        {
            if (idProcesamiento == 1)
            {
                if (Interlocked.Increment(ref intentosA1) <= 10)
                {
                    return Task.FromResult(ResultadoOrquestarMensajeContexto.RenovarLinea(
                        compactacion,
                        idMensaje: 10,
                        idsMensajes: [10],
                        idsProcesamientosInternosMensaje: [1],
                        idConversacion: 10,
                        idLineaConversacion: 100));
                }

                return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
            }

            if (idProcesamiento == 2)
            {
                a2Finalizado.TrySetResult(true);
            }

            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };
        escenario.Control.EjecutarRenovacionAsync = (solicitud, _) =>
        {
            Interlocked.Increment(ref renovaciones);
            return Task.FromResult(new ResultadoRenovarLineaContexto
            {
                IDCompactacionContexto = 50,
                IDLineaConversacion = 60,
                IDMensaje = solicitud.IDMensaje,
                IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
                IDConversacion = solicitud.IDConversacion
            });
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await escenario.Servicio.EncolarAsync(CrearEvento(2, 10), CancellationToken.None);
        await a2Finalizado.Task.WaitAsync(TiempoEspera);

        Assert.Equal(3, renovaciones);
        (IReadOnlyList<long> idsMarcados, string errorMarcado) =
            Assert.Single(lotesMarcadosError);
        Assert.Equal([1L], idsMarcados);
        Assert.Contains("renovaciones consecutivas", errorMarcado, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EncolarAsync_ProcesadorVaciaCola_DebeRetirarloYCrearOtroParaLaConversacion()
    {
        await using EscenarioOrquestadorPrueba escenario = new();
        TaskCompletionSource<bool> primerMensajeFinalizado = CrearFuente();
        TaskCompletionSource<bool> segundoMensajeFinalizado = CrearFuente();

        escenario.Control.EjecutarOrquestacionAsync = (idProcesamiento, _) =>
        {
            if (idProcesamiento == 1)
            {
                primerMensajeFinalizado.TrySetResult(true);
            }
            else
            {
                segundoMensajeFinalizado.TrySetResult(true);
            }

            return Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await primerMensajeFinalizado.Task.WaitAsync(TiempoEspera);
        await EsperarHastaAsync(() => ContarLogs(escenario, "Procesador de conversacion retirado") == 1);

        await escenario.Servicio.EncolarAsync(CrearEvento(2, 10), CancellationToken.None);
        await segundoMensajeFinalizado.Task.WaitAsync(TiempoEspera);
        await EsperarHastaAsync(() => ContarLogs(escenario, "Procesador de conversacion retirado") == 2);
        await EsperarHastaAsync(() => escenario.Control.AlcancesDispuestos == 2);

        Assert.Equal(2, ContarLogs(escenario, "Procesador de conversacion creado"));
        Assert.Equal(2, escenario.Control.AlcancesCreados);
        Assert.Equal(2, escenario.Control.AlcancesDispuestos);
        escenario.RegistroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task DisposeAsync_ProcesamientoActivo_DebeCancelarYEsperarSuFinalizacion()
    {
        await using EscenarioOrquestadorPrueba escenario = new();
        TaskCompletionSource<bool> procesamientoIniciado = CrearFuente();
        TaskCompletionSource<bool> cancelacionObservada = CrearFuente();
        TaskCompletionSource<bool> permitirFinalizacion = CrearFuente();

        escenario.Control.EjecutarOrquestacionAsync = async (_, cancellationToken) =>
        {
            procesamientoIniciado.TrySetResult(true);

            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                cancelacionObservada.TrySetResult(true);
                await permitirFinalizacion.Task;
                throw;
            }

            return ResultadoOrquestarMensajeContexto.Procesado();
        };

        await escenario.Servicio.EncolarAsync(CrearEvento(1, 10), CancellationToken.None);
        await procesamientoIniciado.Task.WaitAsync(TiempoEspera);

        Task disposicion = escenario.Servicio.DisposeAsync().AsTask();

        await cancelacionObservada.Task.WaitAsync(TiempoEspera);
        Assert.False(disposicion.IsCompleted);

        permitirFinalizacion.TrySetResult(true);
        await disposicion.WaitAsync(TiempoEspera);

        Assert.Equal(1, escenario.Control.AlcancesDispuestos);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            escenario.Servicio.EncolarAsync(CrearEvento(2, 10), CancellationToken.None));
    }

    private static EventoMensajeriaEntrada CrearEvento(
        long idProcesamiento,
        long idConversacion,
        string estado = "pendiente",
        DateTime? fechaCreacion = null)
    {
        return new EventoMensajeriaEntrada
        {
            IDMensaje = idProcesamiento * 10,
            IDProcesamientoInternoMensaje = idProcesamiento,
            IDEstadoProcesamientoInternoMensaje = estado,
            IDConversacion = idConversacion,
            IDLineaConversacion = idConversacion * 10,
            FechaCreacion = fechaCreacion ?? DateTime.UtcNow
        };
    }

    private static ResultadoCompactacionIntencionContexto CrearCompactacion()
    {
        return ResultadoCompactacionIntencionContexto.Exito(
            "snapshot",
            new InformacionTecnicaLlamadaIAContexto
            {
                Proveedor = "fake",
                Modelo = "fake",
                Adaptador = "fake",
                AccionDecidida = "Compactar"
            });
    }

    private static TaskCompletionSource<bool> CrearFuente()
    {
        return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private static void ActualizarMaximo(ref int maximoActual, int valor)
    {
        while (true)
        {
            int valorActual = maximoActual;

            if (valor <= valorActual)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref maximoActual, valor, valorActual) == valorActual)
            {
                return;
            }
        }
    }

    private static int ContarLogs(EscenarioOrquestadorPrueba escenario, string texto)
    {
        return escenario.RegistroLogger.Entradas.Count(entrada =>
            entrada.Mensaje.Contains(texto, StringComparison.Ordinal));
    }

    private static async Task EsperarHastaAsync(Func<bool> condicion)
    {
        using CancellationTokenSource espera = new(TiempoEspera);

        while (!condicion())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), espera.Token);
        }
    }

    private sealed class EscenarioOrquestadorPrueba : IAsyncDisposable
    {
        private readonly ServiceProvider proveedorServicios;

        public EscenarioOrquestadorPrueba(
            int maximoConversacionesConcurrentes = 16,
            TimeSpan? tiempoInactividad = null,
            int cantidadMaximaMensajesPorLote = 1)
        {
            Control = new ControlOrquestacionPrueba();
            RegistroLogger = new RegistroLoggerPrueba();
            ServiceCollection servicios = new();
            servicios.AddSingleton(Control);
            servicios.AddScoped<IOrquestarMensajeContextoAplicacion>(proveedor =>
                new OrquestarMensajeContextoAplicacionPrueba(
                    proveedor.GetRequiredService<ControlOrquestacionPrueba>()));
            servicios.AddScoped<IRenovarLineaContextoAplicacion>(proveedor =>
                new RenovarLineaContextoAplicacionPrueba(
                    proveedor.GetRequiredService<ControlOrquestacionPrueba>()));
            proveedorServicios = servicios.BuildServiceProvider();

            Servicio = new OrquestadorContextoServicio(
                proveedorServicios.GetRequiredService<IServiceScopeFactory>(),
                new ConfiguracionOrquestadorContexto
                {
                    MaximoConversacionesConcurrentes = maximoConversacionesConcurrentes
                },
                new ConfiguracionAgrupacionMensajesEntrada
                {
                    TiempoInactividad = tiempoInactividad ?? TimeSpan.FromSeconds(2),
                    CantidadMaximaMensajesPorLote = cantidadMaximaMensajesPorLote
                },
                new LoggerOrquestadorPrueba(RegistroLogger));
        }

        public ControlOrquestacionPrueba Control { get; }
        public RegistroLoggerPrueba RegistroLogger { get; }
        public OrquestadorContextoServicio Servicio { get; }

        public async ValueTask DisposeAsync()
        {
            await Servicio.DisposeAsync();
            await proveedorServicios.DisposeAsync();
        }
    }

    private sealed class ControlOrquestacionPrueba
    {
        private int alcancesCreados;
        private int alcancesDispuestos;

        public Func<long, CancellationToken, Task<ResultadoOrquestarMensajeContexto>> EjecutarOrquestacionAsync { get; set; }
            = (_, _) => Task.FromResult(ResultadoOrquestarMensajeContexto.Procesado());

        public Func<IReadOnlyList<long>, CancellationToken, Task<ResultadoOrquestarMensajeContexto>>? EjecutarLoteOrquestacionAsync { get; set; }

        public Func<IReadOnlyList<long>, string, CancellationToken, Task>? MarcarErroresLoteAsync { get; set; }

        public Func<SolicitudRenovarLineaContexto, CancellationToken, Task<ResultadoRenovarLineaContexto>> EjecutarRenovacionAsync { get; set; }
            = (solicitud, _) => Task.FromResult(new ResultadoRenovarLineaContexto
            {
                IDCompactacionContexto = 1,
                IDLineaConversacion = solicitud.IDLineaConversacionOrigen + 1,
                IDMensaje = solicitud.IDMensaje,
                IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
                IDConversacion = solicitud.IDConversacion
            });

        public int AlcancesCreados => Volatile.Read(ref alcancesCreados);
        public int AlcancesDispuestos => Volatile.Read(ref alcancesDispuestos);

        public void RegistrarAlcanceCreado()
        {
            Interlocked.Increment(ref alcancesCreados);
        }

        public void RegistrarAlcanceDispuesto()
        {
            Interlocked.Increment(ref alcancesDispuestos);
        }
    }

    private sealed class OrquestarMensajeContextoAplicacionPrueba : IOrquestarMensajeContextoAplicacion, IAsyncDisposable
    {
        private readonly ControlOrquestacionPrueba control;

        public OrquestarMensajeContextoAplicacionPrueba(ControlOrquestacionPrueba control)
        {
            this.control = control;
            control.RegistrarAlcanceCreado();
        }

        public Task<ResultadoOrquestarMensajeContexto> EjecutarAsync(
            long idProcesamientoInternoMensaje,
            CancellationToken cancellationToken)
        {
            return control.EjecutarOrquestacionAsync(idProcesamientoInternoMensaje, cancellationToken);
        }

        public Task<ResultadoOrquestarMensajeContexto> EjecutarAsync(
            IReadOnlyList<long> idsProcesamientosInternosMensaje,
            CancellationToken cancellationToken)
        {
            if (control.EjecutarLoteOrquestacionAsync is not null)
            {
                return control.EjecutarLoteOrquestacionAsync(
                    idsProcesamientosInternosMensaje,
                    cancellationToken);
            }

            return control.EjecutarOrquestacionAsync(
                Assert.Single(idsProcesamientosInternosMensaje),
                cancellationToken);
        }

        public Task MarcarErroresLoteAsync(
            IReadOnlyList<long> idsProcesamientosInternosMensaje,
            string error,
            CancellationToken cancellationToken)
        {
            if (control.MarcarErroresLoteAsync is not null)
            {
                return control.MarcarErroresLoteAsync(
                    idsProcesamientosInternosMensaje,
                    error,
                    cancellationToken);
            }

            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            control.RegistrarAlcanceDispuesto();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RenovarLineaContextoAplicacionPrueba : IRenovarLineaContextoAplicacion
    {
        private readonly ControlOrquestacionPrueba control;

        public RenovarLineaContextoAplicacionPrueba(ControlOrquestacionPrueba control)
        {
            this.control = control;
        }

        public Task<ResultadoRenovarLineaContexto> EjecutarAsync(
            SolicitudRenovarLineaContexto solicitud,
            CancellationToken cancellationToken)
        {
            return control.EjecutarRenovacionAsync(solicitud, cancellationToken);
        }
    }

    private sealed class LoggerOrquestadorPrueba : ILogger<OrquestadorContextoServicio>
    {
        private readonly RegistroLoggerPrueba registro;

        public LoggerOrquestadorPrueba(RegistroLoggerPrueba registro)
        {
            this.registro = registro;
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            registro.Registrar(new EntradaLogPrueba(
                logLevel,
                typeof(OrquestadorContextoServicio).FullName ?? nameof(OrquestadorContextoServicio),
                formatter(state, exception),
                exception));
        }
    }
}
