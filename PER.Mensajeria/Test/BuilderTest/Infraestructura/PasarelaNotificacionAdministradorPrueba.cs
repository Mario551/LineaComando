using System.Collections.Concurrent;
using PER.Mensajeria.Core.Notificacion;

namespace BuilderTest.Infraestructura;

/// <summary>
/// Estado compartido de la pasarela de notificaciones usada en las pruebas. Se registra
/// como singleton antes de construir el host para que
/// <c>AgregarPasarelaNotificacionAdministrador&lt;PasarelaNotificacionAdministradorPrueba&gt;()</c>
/// pueda resolver la pasarela y la prueba conserve lo que se entrego.
/// </summary>
public sealed class EstadoPasarelaNotificacionAdministradorPrueba
{
    private readonly ConcurrentQueue<NotificacionAdministrador> recibidas = new();
    private readonly TaskCompletionSource<NotificacionAdministrador> primera = new(
        TaskCreationOptions.RunContinuationsAsynchronously);

    public IReadOnlyList<NotificacionAdministrador> Recibidas => recibidas.ToList();

    /// <summary>Se completa con la primera notificacion entregada.</summary>
    public Task<NotificacionAdministrador> PrimeraNotificacion => primera.Task;

    internal void Registrar(NotificacionAdministrador notificacion)
    {
        recibidas.Enqueue(notificacion);
        primera.TrySetResult(notificacion);
    }
}

/// <summary>
/// Pasarela espia que sustituye a la pasarela de log del host y guarda las
/// notificaciones que el worker le entrega.
/// </summary>
public sealed class PasarelaNotificacionAdministradorPrueba :
    IPasarelaNotificacionAdministrador
{
    private readonly EstadoPasarelaNotificacionAdministradorPrueba estado;

    public PasarelaNotificacionAdministradorPrueba(
        EstadoPasarelaNotificacionAdministradorPrueba estado)
    {
        this.estado = estado;
    }

    public Task EnviarAsync(
        NotificacionAdministrador notificacion,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        estado.Registrar(notificacion);
        return Task.CompletedTask;
    }
}
