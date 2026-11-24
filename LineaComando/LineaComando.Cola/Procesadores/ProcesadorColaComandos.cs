using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Cola.Colas;
using PER.Comandos.LineaComandos.Cola.Notificaciones;
using PER.Comandos.LineaComandos.Cola.Resultados;
using PER.Comandos.LineaComandos.Atributo;
using PER.Comandos.LineaComandos.Excepcion;
using PER.Comandos.LineaComandos.FactoriaComandos;

namespace PER.Comandos.LineaComandos.Cola.Procesadores
{
    public class ProcesadorColaComandos
    {
        private static readonly TimeSpan EsperaReintentoCarga = TimeSpan.FromSeconds(5);

        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly IColaComandosMemoria _colaComandosMemoria;
        private readonly IPublicadorNotificacionEjecucionComandos _publicadorNotificaciones;
        private readonly ILogger<ProcesadorColaComandos> _logger;
        private readonly int _maxParalelismo;
        private readonly TimeSpan _umbralComandoLargaDuracion;
        private readonly int _maxTareasLargaDuracion;
        private readonly OpcionesProcesadorColaComandos _opciones;
        private readonly ConcurrentDictionary<Task, byte> _tareasEnEjecucion;
        private readonly ConcurrentDictionary<Task, long> _tareasLargaDuracion;
        private readonly ConcurrentDictionary<long, byte> _comandosEnProcesamiento;

        public ProcesadorColaComandos(
            IServiceScopeFactory serviceScopeFactory,
            IColaComandosMemoria colaComandosMemoria,
            IPublicadorNotificacionEjecucionComandos publicadorNotificaciones,
            int maxParalelismo,
            TimeSpan umbralComandoLargaDuracion,
            int maxTareasLargaDuracion,
            ILogger<ProcesadorColaComandos> logger,
            OpcionesProcesadorColaComandos? opciones = null)
        {
            if (maxParalelismo <= 0)
                throw new ArgumentException("El máximo paralelismo debe ser mayor a cero", nameof(maxParalelismo));

            if (umbralComandoLargaDuracion <= TimeSpan.Zero)
                throw new ArgumentException("El umbral de larga duración debe ser mayor a cero", nameof(umbralComandoLargaDuracion));

            if (maxTareasLargaDuracion <= 0)
                throw new ArgumentException("El máximo de tareas de larga duración debe ser mayor a cero", nameof(maxTareasLargaDuracion));

            _opciones = opciones ?? new OpcionesProcesadorColaComandos();
            ValidarOpciones(_opciones);

            _serviceScopeFactory = serviceScopeFactory ?? throw new ArgumentNullException(nameof(serviceScopeFactory));
            _colaComandosMemoria = colaComandosMemoria ?? throw new ArgumentNullException(nameof(colaComandosMemoria));
            _publicadorNotificaciones = publicadorNotificaciones ?? throw new ArgumentNullException(nameof(publicadorNotificaciones));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _maxParalelismo = maxParalelismo;
            _umbralComandoLargaDuracion = umbralComandoLargaDuracion;
            _maxTareasLargaDuracion = maxTareasLargaDuracion;
            _tareasEnEjecucion = new ConcurrentDictionary<Task, byte>();
            _tareasLargaDuracion = new ConcurrentDictionary<Task, long>();
            _comandosEnProcesamiento = new ConcurrentDictionary<long, byte>();
        }

        private static void ValidarOpciones(OpcionesProcesadorColaComandos opciones)
        {
            if (opciones.IntervaloLatido <= TimeSpan.Zero)
                throw new ArgumentException("El intervalo de latido debe ser mayor a cero", nameof(opciones));

            if (opciones.LimiteIntentoGuardado <= TimeSpan.Zero)
                throw new ArgumentException("El límite por intento de guardado debe ser mayor a cero", nameof(opciones));

            if (opciones.MaxIntentosGuardado <= 0)
                throw new ArgumentException("El número de intentos de guardado debe ser mayor a cero", nameof(opciones));

            if (opciones.EsperaReintentoGuardado < TimeSpan.Zero)
                throw new ArgumentException("La espera de reintento de guardado no puede ser negativa", nameof(opciones));

            if (opciones.TiempoMaximoEjecucion is TimeSpan tiempoMaximo && tiempoMaximo <= TimeSpan.Zero)
                throw new ArgumentException("El tiempo máximo de ejecución debe ser mayor a cero", nameof(opciones));

            if (opciones.MargenCancelacion < TimeSpan.Zero)
                throw new ArgumentException("El margen de cancelación no puede ser negativo", nameof(opciones));
        }

        public async Task StartAsync(CancellationToken token)
        {
            _logger.LogInformation(
                "ProcesadorColaComandos iniciado con paralelismo máximo de {MaxParalelismo}, umbral de larga duración de {UmbralLargaDuracion} y máximo de {MaxTareasLargaDuracion} tareas largas",
                _maxParalelismo,
                _umbralComandoLargaDuracion,
                _maxTareasLargaDuracion);

            using CancellationTokenSource cancelarTareasAuxiliares = new();
            Task tareaLatido = RenovarLatidosAsync(cancelarTareasAuxiliares.Token);

            try
            {
                await MarcarInterrumpidosPorReinicioConReintentoAsync(token);
                await CargarPendientesConReintentoAsync(token);

                using SemaphoreSlim semaforoParalelismo = new(_maxParalelismo, _maxParalelismo);
                using SemaphoreSlim semaforoLargaDuracion = new(_maxTareasLargaDuracion, _maxTareasLargaDuracion);

                try
                {
                    await foreach (ComandoEnCola comando in _colaComandosMemoria.LeerAsync(token))
                    {
                        LimpiarTareasCompletadas();

                        await semaforoParalelismo.WaitAsync(token);

                        Task tarea = ProcesarComandoConLiberacionAsync(
                            comando,
                            semaforoParalelismo,
                            semaforoLargaDuracion,
                            token);

                        _tareasEnEjecucion.TryAdd(tarea, 0);
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    _logger.LogWarning("ProcesadorColaComandos cancelado");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error en el consumo de comandos en memoria");
                }

                Task[] tareasPendientes = _tareasEnEjecucion.Keys
                    .Concat(_tareasLargaDuracion.Keys)
                    .Distinct()
                    .ToArray();

                if (tareasPendientes.Length > 0)
                {
                    _logger.LogInformation("Esperando que terminen {Count} tareas pendientes", tareasPendientes.Length);
                    try
                    {
                        await Task.WhenAll(tareasPendientes);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Una o más tareas de comandos finalizaron con error no controlado");
                    }
                }

                _logger.LogInformation("ProcesadorColaComandos finalizado");
            }
            finally
            {
                cancelarTareasAuxiliares.Cancel();
                await EsperarTareaAuxiliarAsync(tareaLatido, "latido");
            }
        }

        private async Task RenovarLatidosAsync(CancellationToken token)
        {
            try
            {
                using PeriodicTimer temporizador = new(_opciones.IntervaloLatido);

                while (await temporizador.WaitForNextTickAsync(token))
                {
                    long[] ids = _comandosEnProcesamiento.Keys.ToArray();
                    if (ids.Length == 0)
                        continue;

                    try
                    {
                        using IServiceScope scope = _serviceScopeFactory.CreateScope();
                        IAlmacenColaComandos almacen =
                            scope.ServiceProvider.GetRequiredService<IAlmacenColaComandos>();

                        await almacen.RenovarLatidoProcesamientoAsync(ids, token);
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(
                            ex,
                            "Error renovando el latido de {Cantidad} comandos en procesamiento",
                            ids.Length);
                    }
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en el bucle de renovación del latido de procesamiento");
            }
        }

        private async Task MarcarInterrumpidosPorReinicioConReintentoAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using IServiceScope scope = _serviceScopeFactory.CreateScope();
                    IAlmacenColaComandos almacen =
                        scope.ServiceProvider.GetRequiredService<IAlmacenColaComandos>();

                    IEnumerable<ComandoEnCola> interrumpidos =
                        await almacen.MarcarComandosInterrumpidosPorReinicioAsync(token)
                        ?? Enumerable.Empty<ComandoEnCola>();

                    foreach (ComandoEnCola comando in interrumpidos)
                        NotificarInterrumpidoPorReinicio(comando);

                    return;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Error marcando los comandos interrumpidos por el reinicio. Se reintentará en {EsperaTotalSegundos} segundos.",
                        EsperaReintentoCarga.TotalSeconds);

                    await Task.Delay(EsperaReintentoCarga, token);
                }
            }
        }

        private void NotificarInterrumpidoPorReinicio(ComandoEnCola comando)
        {
            string mensaje = string.IsNullOrWhiteSpace(comando.MensajeError)
                ? "Interrumpido: el proceso se reinició durante la ejecución"
                : comando.MensajeError;

            _logger.LogWarning(
                "Comando {ComandoId} marcado como fallido: {Mensaje}",
                comando.Id,
                mensaje);

            NotificarEjecucionSinInterrumpir(
                Guid.NewGuid(),
                comando,
                NotificacionEjecucionComandoTipo.Fallida,
                OrigenEjecucionComandoTipo.Directo,
                null,
                null,
                null,
                mensaje);

            _colaComandosMemoria.CompletarResultado(
                comando.Id,
                ResultadoComando.Fallo(mensaje, TimeSpan.Zero));
        }

        private async Task EsperarTareaAuxiliarAsync(Task tarea, string nombre)
        {
            try
            {
                await tarea;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "La tarea auxiliar {Nombre} terminó con error", nombre);
            }
        }

        private async Task CargarPendientesConReintentoAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await _colaComandosMemoria.CargarPendientesDesdeBaseDatosAsync(token);
                    return;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Error cargando comandos pendientes desde base de datos. Se reintentará en {EsperaTotalSegundos} segundos.",
                        EsperaReintentoCarga.TotalSeconds);

                    await Task.Delay(EsperaReintentoCarga, token);
                }
            }
        }

        private async Task ProcesarComandoConLiberacionAsync(
            ComandoEnCola comando,
            SemaphoreSlim semaforoParalelismo,
            SemaphoreSlim semaforoLargaDuracion,
            CancellationToken token)
        {
            bool cupoParalelismoLiberado = false;
            bool cupoLargaDuracionAdquirido = false;

            Task tareaEjecucion = ProcesarComandoAsync(comando, token);

            using CancellationTokenSource cancelarEsperaUmbral = new();

            try
            {
                Task esperaUmbral = Task.Delay(_umbralComandoLargaDuracion, cancelarEsperaUmbral.Token);

                Task primeraTarea = await Task.WhenAny(tareaEjecucion, esperaUmbral);

                if (primeraTarea == tareaEjecucion || tareaEjecucion.IsCompleted)
                {
                    cancelarEsperaUmbral.Cancel();
                    await tareaEjecucion;
                    return;
                }

                if (token.IsCancellationRequested)
                {
                    await tareaEjecucion;
                    return;
                }

                _logger.LogInformation(
                    "El comando `{ComandoId}` superó el umbral de larga duración {UmbralLargaDuracion} y espera un cupo en las tareas de largas duración.",
                    comando.Id,
                    _umbralComandoLargaDuracion);

                using CancellationTokenSource cancelarEsperaCupo = CancellationTokenSource.CreateLinkedTokenSource(token);
                Task esperaCupoLargaDuracion = semaforoLargaDuracion.WaitAsync(cancelarEsperaCupo.Token);
                Task siguienteTarea = await Task.WhenAny(tareaEjecucion, esperaCupoLargaDuracion);

                if (siguienteTarea == tareaEjecucion || tareaEjecucion.IsCompleted)
                {
                    cancelarEsperaCupo.Cancel();
                    try
                    {
                        await esperaCupoLargaDuracion;
                        semaforoLargaDuracion.Release();
                    }
                    catch (OperationCanceledException) when (cancelarEsperaCupo.IsCancellationRequested)
                    { }

                    await tareaEjecucion;
                    return;
                }

                try
                {
                    await esperaCupoLargaDuracion;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    await tareaEjecucion;
                    return;
                }

                if (token.IsCancellationRequested || tareaEjecucion.IsCompleted)
                {
                    semaforoLargaDuracion.Release();
                    await tareaEjecucion;
                    return;
                }

                cupoLargaDuracionAdquirido = true;
                _tareasLargaDuracion.TryAdd(tareaEjecucion, comando.Id);

                semaforoParalelismo.Release();
                cupoParalelismoLiberado = true;

                _logger.LogInformation(
                    "El comando {ComandoId} continúa como tarea de larga duración. Tareas largas activas: {TareasLargaDuracionActivas}/{MaxTareasLargaDuracion}",
                    comando.Id,
                    _tareasLargaDuracion.Count,
                    _maxTareasLargaDuracion);

                await tareaEjecucion;
            }
            finally
            {
                cancelarEsperaUmbral.Cancel();
                _tareasLargaDuracion.TryRemove(tareaEjecucion, out _);

                if (cupoLargaDuracionAdquirido)
                    semaforoLargaDuracion.Release();

                if (!cupoParalelismoLiberado)
                    semaforoParalelismo.Release();
            }
        }

        private async Task ProcesarComandoAsync(ComandoEnCola comandoEnCola, CancellationToken token)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            Guid ejecucionId = Guid.NewGuid();
            OrigenEjecucionComandoTipo origen = OrigenEjecucionComandoTipo.Directo;
            string? codigoOrigen = null;
            long? agregadoId = null;
            bool ejecucionIniciada = false;
            bool comandoTomado = false;
            bool interrumpido = false;
            Task<ResultadoComando>? ejecucionSinCancelar = null;
            ResultadoComando resultado = ResultadoComando.Fallo("El comando no llegó a ejecutarse.", TimeSpan.Zero);
            PayloadResultadoComando? payloadResultado = null;
            IServiceScope? scope = null;
            IAlmacenColaComandos? almacenColaComandos = null;

            try
            {
                try
                {
                    scope = _serviceScopeFactory.CreateScope();
                    almacenColaComandos = scope.ServiceProvider.GetRequiredService<IAlmacenColaComandos>();
                    IFactoriaAbstractaComandos<string, ResultadoComando> factoriaComandos = scope.ServiceProvider.GetRequiredService<IFactoriaAbstractaComandos<string, ResultadoComando>>();
                    IRegistroProcesadoresSerializacionResultadosComando?
                        registroProcesadoresSerializacionResultados =
                            scope.ServiceProvider.GetService<IRegistroProcesadoresSerializacionResultadosComando>();
                    IAlmacenamientoPayloadResultadoComando? almacenamientoPayload = scope.ServiceProvider.GetService<IAlmacenamientoPayloadResultadoComando>();

                    _logger.LogInformation(
                        "Procesando comando {ComandoId}: {RutaComando}",
                        comandoEnCola.Id,
                        comandoEnCola.RutaComando);

                    IEnumerable<ComandoEnCola>? comandosProcesando = await almacenColaComandos.MarcarComandosProcesandoAsync(
                        new[] { comandoEnCola.Id },
                        token);

                    ComandoEnCola? comandoObtenido = comandosProcesando?.FirstOrDefault();

                    if (comandoObtenido is null)
                    {
                        _logger.LogWarning(
                            "El comando {ComandoId} ya no estaba pendiente; otra instancia lo tomó y este proceso no lo ejecutará",
                            comandoEnCola.Id);

                        _colaComandosMemoria.CompletarResultado(
                            comandoEnCola.Id,
                            ResultadoComando.Fallo(
                                "El comando fue tomado por otra instancia de procesamiento.",
                                TimeSpan.Zero));

                        return;
                    }

                    comandoEnCola = comandoObtenido;
                    comandoTomado = true;
                    _comandosEnProcesamiento.TryAdd(comandoEnCola.Id, 0);

                    ResultadoArgumentosLineaComando argumentos = ArgumentosLineaComando.Parsear(comandoEnCola.Argumentos);

                    if (argumentos.Data is not null
                        && !string.IsNullOrWhiteSpace(comandoEnCola.DatosDeComando))
                    {
                        throw new ErrorDeSintaxisExcepcion(
                            "El comando persistido contiene --data y DatosDeComando simultáneamente.");
                    }

                    (origen, codigoOrigen, agregadoId) = ObtenerMetadatosOrigen(argumentos.Parametros);
                    ejecucionIniciada = true;
                    NotificarEjecucionSinInterrumpir(
                        ejecucionId,
                        comandoEnCola,
                        NotificacionEjecucionComandoTipo.Iniciada,
                        origen,
                        codigoOrigen,
                        agregadoId,
                        null,
                        null);

                    string? data = argumentos.Data ?? comandoEnCola.DatosDeComando;
                    LineaComando lineaComando = ParsearLineaComando(
                        comandoEnCola,
                        argumentos.Parametros,
                        data);
                    var comando = factoriaComandos.Crear(lineaComando);
                    TimeSpan? tiempoMaximo = ObtenerTiempoMaximo(comando);

                    using CancellationTokenSource limite = CancellationTokenSource.CreateLinkedTokenSource(token);
                    if (tiempoMaximo is TimeSpan maximo)
                        limite.CancelAfter(maximo);

                    Task<ResultadoComando> ejecucion = comando.EjecutarAsync(lineaComando.Data ?? string.Empty, limite.Token);

                    try
                    {
                        resultado = await EsperarEjecucionAsync(ejecucion, limite.Token, token);
                    }
                    catch (OperationCanceledException) when (limite.IsCancellationRequested && !token.IsCancellationRequested)
                    {
                        stopwatch.Stop();
                        resultado = ResultadoComando.Fallo(
                            $"Tiempo máximo de ejecución superado ({tiempoMaximo})",
                            stopwatch.Elapsed);
                        _logger.LogWarning(
                            "El comando {ComandoId} superó el tiempo máximo de ejecución {TiempoMaximo} y se canceló",
                            comandoEnCola.Id,
                            tiempoMaximo);
                    }
                    catch (TimeoutException)
                    {
                        stopwatch.Stop();
                        ejecucionSinCancelar = ejecucion;
                        resultado = ResultadoComando.Fallo(
                            $"Tiempo máximo de ejecución superado ({tiempoMaximo}); el comando no respondió a la cancelación",
                            stopwatch.Elapsed);
                        _logger.LogError(
                            "El comando {ComandoId} superó el tiempo máximo {TiempoMaximo} y no respondió a la cancelación en {MargenCancelacion}; se marca fallido",
                            comandoEnCola.Id,
                            tiempoMaximo,
                            _opciones.MargenCancelacion);
                    }

                    stopwatch.Stop();
                    resultado.Duracion = stopwatch.Elapsed;
                    payloadResultado = await CrearPayloadResultadoAsync(
                        comandoEnCola.RutaComando,
                        comandoEnCola.Id,
                        resultado,
                        registroProcesadoresSerializacionResultados,
                        almacenamientoPayload,
                        CancellationToken.None);

                    _logger.LogInformation("Comando {ComandoId} procesado. Exitoso: {Exitoso}, Duración: {Duracion}ms",
                        comandoEnCola.Id, resultado.Exitoso, resultado.Duracion.TotalMilliseconds);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    stopwatch.Stop();
                    interrumpido = true;
                    resultado = ResultadoComando.Fallo(
                        "Interrumpido por apagado del servicio",
                        stopwatch.Elapsed);

                    if (ejecucionIniciada)
                    {
                        NotificarEjecucionSinInterrumpir(
                            ejecucionId,
                            comandoEnCola,
                            NotificacionEjecucionComandoTipo.Interrumpida,
                            origen,
                            codigoOrigen,
                            agregadoId,
                            stopwatch.Elapsed,
                            "La ejecución fue interrumpida por apagado del servicio.");
                    }

                    _logger.LogWarning("Ejecución del comando {ComandoId} interrumpida por apagado del servicio", comandoEnCola.Id);
                }
                catch (Exception ex)
                {
                    stopwatch.Stop();
                    resultado = ResultadoComando.Fallo(
                        $"Excepción durante la ejecución: {ex.Message}",
                        stopwatch.Elapsed);

                    _logger.LogError(ex, "Error procesando comando {ComandoId}", comandoEnCola.Id);
                }

                if (!comandoTomado)
                {
                    _colaComandosMemoria.CompletarResultado(comandoEnCola.Id, resultado);
                    return;
                }

                if (interrumpido)
                {
                    ResultadoGuardado guardadoInterrumpido = await GuardarResultadoConReintentosAsync(
                        comandoEnCola.Id,
                        resultado,
                        null);

                    if (guardadoInterrumpido.Error is not null)
                    {
                        NotificarErrorPersistencia(
                            ejecucionId,
                            comandoEnCola,
                            origen,
                            codigoOrigen,
                            agregadoId,
                            resultado.Duracion,
                            guardadoInterrumpido.Error,
                            ejecucionIniciada);
                    }

                    _colaComandosMemoria.CompletarResultado(comandoEnCola.Id, resultado);
                    return;
                }

                ResultadoGuardado guardado = await GuardarResultadoConReintentosAsync(
                    comandoEnCola.Id,
                    resultado,
                    payloadResultado);

                if (guardado.YaResuelto is ResultadoComandoPersistido yaResuelto)
                {
                    bool completado = string.Equals(yaResuelto.Estado, "completado", StringComparison.Ordinal);
                    _logger.LogWarning(
                        "El comando {ComandoId} ya estaba resuelto como {Estado} ({MensajeError}); se descarta el resultado de esta ejecución",
                        comandoEnCola.Id,
                        yaResuelto.Estado,
                        yaResuelto.MensajeError);

                    if (ejecucionIniciada)
                    {
                        NotificarEjecucionSinInterrumpir(
                            ejecucionId,
                            comandoEnCola,
                            completado
                                ? NotificacionEjecucionComandoTipo.Completada
                                : NotificacionEjecucionComandoTipo.Fallida,
                            origen,
                            codigoOrigen,
                            agregadoId,
                            resultado.Duracion,
                            completado ? null : yaResuelto.MensajeError);
                    }

                    _colaComandosMemoria.CompletarResultado(
                        comandoEnCola.Id,
                        completado
                            ? resultado
                            : ResultadoComando.Fallo(
                                yaResuelto.MensajeError ?? "El comando ya estaba resuelto como fallido.",
                                resultado.Duracion));
                    return;
                }

                Exception? errorPersistencia = guardado.Error;

                if (errorPersistencia is null)
                {
                    NotificarEjecucionSinInterrumpir(
                        ejecucionId,
                        comandoEnCola,
                        resultado.Exitoso
                            ? NotificacionEjecucionComandoTipo.Completada
                            : NotificacionEjecucionComandoTipo.Fallida,
                        origen,
                        codigoOrigen,
                        agregadoId,
                        resultado.Duracion,
                        resultado.Exitoso ? null : resultado.MensajeError);
                    _colaComandosMemoria.CompletarResultado(comandoEnCola.Id, resultado);
                    return;
                }

                NotificarErrorPersistencia(
                    ejecucionId,
                    comandoEnCola,
                    origen,
                    codigoOrigen,
                    agregadoId,
                    resultado.Duracion,
                    errorPersistencia,
                    ejecucionIniciada);

                _colaComandosMemoria.CompletarResultado(
                    comandoEnCola.Id,
                    ResultadoComando.Fallo(
                        $"Error al persistir resultado: {errorPersistencia.Message}",
                        resultado.Duracion));
            }
            finally
            {
                if (comandoTomado)
                    _comandosEnProcesamiento.TryRemove(comandoEnCola.Id, out _);

                // Conserva el cupo y el scope hasta que la ejecución que ignoró la cancelación termine de verdad.
                if (ejecucionSinCancelar is not null)
                    await EsperarEjecucionSinCancelarAsync(ejecucionSinCancelar, comandoEnCola.Id, token);

                scope?.Dispose();
                LimpiarTareasCompletadas();
            }
        }

        private TimeSpan? ObtenerTiempoMaximo(object comando)
        {
            TiempoMaximoEjecucionAttribute? atributo = (TiempoMaximoEjecucionAttribute?)Attribute.GetCustomAttribute(
                comando.GetType(),
                typeof(TiempoMaximoEjecucionAttribute));

            return atributo?.TiempoMaximo ?? _opciones.TiempoMaximoEjecucion;
        }

        /// <summary>TimeoutException: el tiempo máximo venció y el comando siguió sin responder durante el margen.</summary>
        private async Task<ResultadoComando> EsperarEjecucionAsync(
            Task<ResultadoComando> ejecucion,
            CancellationToken tokenLimite,
            CancellationToken token)
        {
            try
            {
                return await ejecucion.WaitAsync(tokenLimite);
            }
            catch (OperationCanceledException) when (tokenLimite.IsCancellationRequested && !ejecucion.IsCompleted)
            {
                if (token.IsCancellationRequested)
                    return await ejecucion;

                return await ejecucion.WaitAsync(_opciones.MargenCancelacion, token);
            }
        }

        private async Task EsperarEjecucionSinCancelarAsync(
            Task<ResultadoComando> ejecucion,
            long comandoId,
            CancellationToken token)
        {
            try
            {
                await ejecucion.WaitAsync(token);
                _logger.LogWarning(
                    "El comando {ComandoId} terminó después de darse por fallido por tiempo máximo; su resultado se descarta",
                    comandoId);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "El comando {ComandoId} terminó con error después de darse por fallido por tiempo máximo",
                    comandoId);
            }
        }

        private async Task<ResultadoGuardado> GuardarResultadoConReintentosAsync(
            long comandoId,
            ResultadoComando resultado,
            PayloadResultadoComando? payloadResultado)
        {
            Exception? ultimoError = null;

            for (int intento = 1; intento <= _opciones.MaxIntentosGuardado; intento++)
            {
                try
                {
                    using CancellationTokenSource limiteIntento =
                        new(_opciones.LimiteIntentoGuardado);
                    using IServiceScope scope = _serviceScopeFactory.CreateScope();
                    IAlmacenColaComandos almacen =
                        scope.ServiceProvider.GetRequiredService<IAlmacenColaComandos>();

                    bool actualizado = await almacen.MarcarComoProcesadoAsync(
                        comandoId,
                        resultado,
                        payloadResultado,
                        limiteIntento.Token);

                    if (actualizado)
                        return ResultadoGuardado.Guardado;

                    ResultadoComandoPersistido? persistido = await almacen.ObtenerResultadoPersistidoAsync(
                        comandoId,
                        limiteIntento.Token);

                    // Un intento anterior pudo llegar a la base de datos aunque fallara al responder.
                    if (persistido is null || (intento > 1 && EsMismoResultado(persistido, resultado)))
                        return ResultadoGuardado.Guardado;

                    return new ResultadoGuardado(persistido, null);
                }
                catch (Exception ex)
                {
                    ultimoError = ex;
                    _logger.LogWarning(
                        ex,
                        "Fallo al guardar el resultado del comando {ComandoId} (intento {Intento}/{MaxIntentos})",
                        comandoId,
                        intento,
                        _opciones.MaxIntentosGuardado);
                }

                if (intento < _opciones.MaxIntentosGuardado)
                {
                    double factor = Math.Pow(2, intento - 1);
                    TimeSpan espera = TimeSpan.FromMilliseconds(
                        _opciones.EsperaReintentoGuardado.TotalMilliseconds * factor);

                    await Task.Delay(espera);
                }
            }

            _logger.LogError(
                ultimoError,
                "No se pudo guardar el resultado del comando {ComandoId} después de {MaxIntentos} intentos",
                comandoId,
                _opciones.MaxIntentosGuardado);

            return new ResultadoGuardado(null, ultimoError);
        }

        private static bool EsMismoResultado(ResultadoComandoPersistido persistido, ResultadoComando resultado)
        {
            string estado = resultado.Exitoso ? "completado" : "fallido";
            return string.Equals(persistido.Estado, estado, StringComparison.Ordinal)
                && string.Equals(persistido.MensajeError, resultado.MensajeError, StringComparison.Ordinal)
                && (long)persistido.Duracion.TotalMilliseconds == (long)resultado.Duracion.TotalMilliseconds;
        }

        private sealed record ResultadoGuardado(ResultadoComandoPersistido? YaResuelto, Exception? Error)
        {
            public static readonly ResultadoGuardado Guardado = new(null, null);
        }

        private void NotificarErrorPersistencia(
            Guid ejecucionId,
            ComandoEnCola comando,
            OrigenEjecucionComandoTipo origen,
            string? codigoOrigen,
            long? agregadoId,
            TimeSpan duracion,
            Exception error,
            bool ejecucionIniciada)
        {
            if (!ejecucionIniciada)
                return;

            NotificarEjecucionSinInterrumpir(
                ejecucionId,
                comando,
                NotificacionEjecucionComandoTipo.ErrorPersistencia,
                origen,
                codigoOrigen,
                agregadoId,
                duracion,
                error.Message);
        }

        private static (
            OrigenEjecucionComandoTipo Origen,
            string? CodigoOrigen,
            long? AgregadoId) ObtenerMetadatosOrigen(IEnumerable<Parametro> argumentos)
        {
            if (!argumentos.Any())
                return (OrigenEjecucionComandoTipo.Directo, null, null);

            bool tieneOrigen = TryObtenerValorArgumento(argumentos, "--origen", out string? valorOrigen);

            if (!tieneOrigen)
                return (OrigenEjecucionComandoTipo.Directo, null, null);

            TryObtenerValorArgumento(argumentos, "--codigo", out string? codigoOrigen);
            bool tieneAgregado = TryObtenerValorArgumento(argumentos, "--agregado-id", out string? valorAgregado);
            long? agregadoId = null;

            if (tieneAgregado)
            {
                if (!long.TryParse(valorAgregado, out long agregadoParseado))
                    return (OrigenEjecucionComandoTipo.Desconocido, codigoOrigen, null);

                agregadoId = agregadoParseado;
            }

            if (string.IsNullOrWhiteSpace(codigoOrigen))
                return (OrigenEjecucionComandoTipo.Desconocido, codigoOrigen, agregadoId);

            if (string.Equals(valorOrigen, "evento", StringComparison.OrdinalIgnoreCase))
                return (OrigenEjecucionComandoTipo.Evento, codigoOrigen, agregadoId);

            if (string.Equals(valorOrigen, "disparador", StringComparison.OrdinalIgnoreCase))
                return (OrigenEjecucionComandoTipo.Disparador, codigoOrigen, agregadoId);

            return (OrigenEjecucionComandoTipo.Desconocido, codigoOrigen, agregadoId);
        }

        private static bool TryObtenerValorArgumento(
            IEnumerable<Parametro> argumentos,
            string nombre,
            out string? valor)
        {
            foreach (Parametro argumento in argumentos)
            {
                if (string.Equals(argumento.Nombre, nombre, StringComparison.Ordinal))
                {
                    valor = argumento.Valor;
                    return true;
                }
            }

            valor = null;
            return false;
        }

        private void NotificarEjecucionSinInterrumpir(
            Guid ejecucionId,
            ComandoEnCola comando,
            NotificacionEjecucionComandoTipo tipo,
            OrigenEjecucionComandoTipo origen,
            string? codigoOrigen,
            long? agregadoId,
            TimeSpan? duracion,
            string? error)
        {
            try
            {
                _publicadorNotificaciones.Notificar(
                    new NotificacionEjecucionComando(
                        ejecucionId,
                        comando.Id,
                        comando.RutaComando,
                        tipo,
                        origen,
                        codigoOrigen,
                        agregadoId,
                        DateTime.UtcNow,
                        duracion,
                        error));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "No fue posible notificar el estado {TipoNotificacion} del comando {ComandoId}",
                    tipo,
                    comando.Id);
            }
        }

        private static LineaComando ParsearLineaComando(
            ComandoEnCola comandoEnCola,
            ICollection<Parametro> parametros,
            string? data)
        {
            string[] rutaPartes = comandoEnCola.RutaComando.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return new LineaComando(rutaPartes, parametros, data);
        }

        private static async Task<PayloadResultadoComando?> CrearPayloadResultadoAsync(
            string rutaComando,
            long comandoId,
            ResultadoComando resultado,
            IRegistroProcesadoresSerializacionResultadosComando? registroProcesadoresSerializacionResultados,
            IAlmacenamientoPayloadResultadoComando? almacenamientoPayload,
            CancellationToken token)
        {
            if (!resultado.Exitoso
                || resultado.Salida is null
                || registroProcesadoresSerializacionResultados is null
                || almacenamientoPayload is null)
                return null;

            IProcesadorResultadoComando? procesador =
                registroProcesadoresSerializacionResultados.ObtenerPorRutaComando(rutaComando);

            if (procesador is null)
                return null;

            string? contenido = await procesador.SerializarAsync(resultado.Salida, token);

            if (contenido is null)
                return null;

            PayloadResultadoComando payload = new PayloadResultadoComando
            {
                Tipo = procesador.Tipo,
                Version = procesador.Version,
                Formato = procesador.Formato,
                Contenido = contenido
            };

            return await almacenamientoPayload.GuardarAsync(comandoId, payload, token);
        }

        private void LimpiarTareasCompletadas()
        {
            foreach (Task tarea in _tareasEnEjecucion.Keys)
            {
                if (tarea.IsCompleted)
                    _tareasEnEjecucion.TryRemove(tarea, out _);
            }
        }
    }
}
