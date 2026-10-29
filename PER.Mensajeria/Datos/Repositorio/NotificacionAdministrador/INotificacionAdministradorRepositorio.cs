using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.NotificacionAdministrador;

public interface INotificacionAdministradorRepositorio : IRepositorio<DAONotificacionAdministrador>
{
    /// <summary>
    /// Devuelve las notificaciones pendientes mas antiguas, con sus datos, en el
    /// orden de <c>fecha_creacion</c>. Las notificaciones quedan rastreadas para
    /// poder cambiar su estado.
    /// </summary>
    Task<List<DAONotificacionAdministrador>> ObtenerPendientesAsync(
        int cantidad,
        CancellationToken cancellationToken);

    /// <summary>
    /// Devuelve a <c>pendiente</c> las notificaciones que una parada anterior dejo
    /// en <c>en_proceso</c>. Devuelve cuantas se recuperaron.
    /// </summary>
    Task<int> RecuperarEnProcesoAsync(CancellationToken cancellationToken);

    void MarcarEnProceso(DAONotificacionAdministrador notificacion);

    void MarcarEnviada(DAONotificacionAdministrador notificacion, DateTime fechaEnvio);

    /// <summary>Suma un intento y guarda el ultimo error.</summary>
    void RegistrarIntentoFallido(DAONotificacionAdministrador notificacion, string error);

    void MarcarFallida(DAONotificacionAdministrador notificacion, string error);

    void MarcarPendiente(DAONotificacionAdministrador notificacion);
}
