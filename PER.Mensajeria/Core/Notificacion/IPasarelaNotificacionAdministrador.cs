namespace PER.Mensajeria.Core.Notificacion;

/// <summary>
/// Contrato que implementa el host para entregar al administrador las notificaciones
/// registradas por el orquestador.
/// </summary>
/// <remarks>
/// La entrega es <b>al menos una vez</b>: si el host o la pasarela fallan, el worker
/// reintenta la notificacion. Por eso la pasarela recibe el <see cref="NotificacionAdministrador.ID"/>
/// y debe descartar las repeticiones que ya haya entregado cuando la exactitud importe.
/// </remarks>
public interface IPasarelaNotificacionAdministrador
{
    /// <summary>Entrega una notificacion al administrador.</summary>
    Task EnviarAsync(NotificacionAdministrador notificacion, CancellationToken ct);
}
