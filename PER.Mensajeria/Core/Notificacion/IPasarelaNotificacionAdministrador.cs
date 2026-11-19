namespace PER.Mensajeria.Core.Notificacion;

/// <summary>Entrega al menos una vez: la pasarela debe descartar los ID que ya entregó si necesita exactitud.</summary>
public interface IPasarelaNotificacionAdministrador
{
    Task EnviarAsync(NotificacionAdministrador notificacion, CancellationToken ct);
}
