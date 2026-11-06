using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Entrada;

namespace PER.Mensajeria.Servicio.Orquestador;

public sealed class OrquestadorContextoServicio : IOrquestadorContextoServicio
{
    private readonly ConcurrentDictionary<long, ProcesadorConversacionServicio> procesadores = new();
    private readonly IServiceScopeFactory serviceScopeFactory;
    private readonly ILogger<OrquestadorContextoServicio> logger;
    private readonly SemaphoreSlim limiteConversaciones;
    private readonly ConfiguracionAgrupacionMensajesEntrada configuracionAgrupacion;
    private readonly CancellationTokenSource cancelacion = new();
    private readonly object cicloVida = new();
    private Task? tareaDisposicion;
    private bool disponiendo;

    public OrquestadorContextoServicio(
        IServiceScopeFactory serviceScopeFactory,
        ConfiguracionOrquestadorContexto configuracion,
        ConfiguracionAgrupacionMensajesEntrada configuracionAgrupacion,
        ILogger<OrquestadorContextoServicio> logger)
    {
        ArgumentNullException.ThrowIfNull(serviceScopeFactory);
        ArgumentNullException.ThrowIfNull(configuracion);
        ArgumentNullException.ThrowIfNull(configuracionAgrupacion);
        ArgumentNullException.ThrowIfNull(logger);
        configuracionAgrupacion.Validar();

        if (configuracion.MaximoConversacionesConcurrentes <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(configuracion),
                configuracion.MaximoConversacionesConcurrentes,
                "El maximo de conversaciones concurrentes debe ser mayor que cero.");
        }

        this.serviceScopeFactory = serviceScopeFactory;
        this.configuracionAgrupacion = configuracionAgrupacion;
        this.logger = logger;
        limiteConversaciones = new SemaphoreSlim(
            configuracion.MaximoConversacionesConcurrentes,
            configuracion.MaximoConversacionesConcurrentes);
    }

    public Task EncolarAsync(EventoMensajeriaEntrada eventoMensajeria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(eventoMensajeria);
        cancellationToken.ThrowIfCancellationRequested();

        lock (cicloVida)
        {
            ObjectDisposedException.ThrowIf(disponiendo, this);

            while (true)
            {
                ProcesadorConversacionServicio procesador = procesadores.GetOrAdd(
                    eventoMensajeria.IDConversacion,
                    CrearProcesador);

                if (procesador.IntentarEncolar(eventoMensajeria))
                {
                    logger.LogDebug(
                        "Evento entregado al procesador de conversacion. IDProcesamientoInternoMensaje={IDProcesamientoInternoMensaje}, IDConversacion={IDConversacion}",
                        eventoMensajeria.IDProcesamientoInternoMensaje,
                        eventoMensajeria.IDConversacion);
                    return Task.CompletedTask;
                }

                RetirarProcesador(eventoMensajeria.IDConversacion, procesador);
            }
        }
    }

    public Task EncolarRehidratadosAsync(
        IReadOnlyList<EventoMensajeriaEntrada> eventosMensajeria,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(eventosMensajeria);
        cancellationToken.ThrowIfCancellationRequested();

        // Criterio de orden: por fecha de creacion del procesamiento (la de la base) y,
        // para fechas iguales, por ID de procesamiento. El indice original solo desempata
        // eventos totalmente equivalentes para conservar el orden de llegada.
        List<EventoMensajeriaEntrada> eventosOrdenados = eventosMensajeria
            .Select((evento, indice) => (Evento: evento, Indice: indice))
            .OrderBy(elemento => elemento.Evento.FechaCreacion)
            .ThenBy(elemento => elemento.Evento.IDProcesamientoInternoMensaje)
            .ThenBy(elemento => elemento.Indice)
            .Select(elemento => elemento.Evento)
            .ToList();

        foreach (IGrouping<long, EventoMensajeriaEntrada> grupo in eventosOrdenados
                     .GroupBy(evento => evento.IDConversacion))
        {
            EntregarRehidratados(grupo.Key, grupo.ToList());
        }

        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        lock (cicloVida)
        {
            if (tareaDisposicion is null)
            {
                disponiendo = true;
                ProcesadorConversacionServicio[] procesadoresActivos = procesadores.Values
                    .Distinct()
                    .ToArray();
                tareaDisposicion = DisponerAsync(procesadoresActivos);
            }

            return new ValueTask(tareaDisposicion);
        }
    }

    private void EntregarRehidratados(
        long idConversacion,
        IReadOnlyList<EventoMensajeriaEntrada> eventosMensajeria)
    {
        lock (cicloVida)
        {
            ObjectDisposedException.ThrowIf(disponiendo, this);

            while (true)
            {
                ProcesadorConversacionServicio procesador = procesadores.GetOrAdd(
                    idConversacion,
                    CrearProcesador);

                if (procesador.IntentarEncolarVarios(eventosMensajeria))
                {
                    logger.LogDebug(
                        "Eventos rehidratados entregados al procesador de conversacion. Cantidad={Cantidad}, IDConversacion={IDConversacion}",
                        eventosMensajeria.Count,
                        idConversacion);
                    return;
                }

                RetirarProcesador(idConversacion, procesador);
            }
        }
    }

    private ProcesadorConversacionServicio CrearProcesador(long idConversacion)
    {
        logger.LogDebug(
            "Procesador de conversacion creado. IDConversacion={IDConversacion}",
            idConversacion);

        return new ProcesadorConversacionServicio(
            idConversacion,
            serviceScopeFactory,
            limiteConversaciones,
            configuracionAgrupacion,
            RetirarProcesador,
            cancelacion.Token,
            logger);
    }

    private void RetirarProcesador(
        long idConversacion,
        ProcesadorConversacionServicio procesador)
    {
        bool retirado = ((ICollection<KeyValuePair<long, ProcesadorConversacionServicio>>)procesadores)
            .Remove(new KeyValuePair<long, ProcesadorConversacionServicio>(idConversacion, procesador));

        if (retirado)
        {
            logger.LogDebug(
                "Procesador de conversacion retirado. IDConversacion={IDConversacion}",
                idConversacion);
        }
    }

    private async Task DisponerAsync(IReadOnlyCollection<ProcesadorConversacionServicio> procesadoresActivos)
    {
        await Task.Yield();

        try
        {
            try
            {
                cancelacion.Cancel();
            }
            catch (Exception excepcion)
            {
                logger.LogError(excepcion, "Error notificando la cancelacion de los procesadores de conversacion.");
            }

            await Task.WhenAll(procesadoresActivos.Select(procesador => procesador.Finalizacion));
        }
        finally
        {
            procesadores.Clear();
            limiteConversaciones.Dispose();
            cancelacion.Dispose();
        }
    }
}
