namespace PER.Mensajeria.Aplicacion.Notificacion;

/// <summary>No abre transacción propia: se confirma o revierte con la del productor.</summary>
public interface IRegistroNotificacionAdministrador
{
    Task<long> RegistrarAsync(
        SolicitudRegistroNotificacionAdministrador solicitud,
        CancellationToken cancellationToken);
}
