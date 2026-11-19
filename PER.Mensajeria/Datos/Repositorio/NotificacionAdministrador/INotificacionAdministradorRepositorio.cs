using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.NotificacionAdministrador;

public interface INotificacionAdministradorRepositorio : IRepositorio<DAONotificacionAdministrador>
{
    /// <summary>Las más antiguas por fecha_creacion, rastreadas para poder cambiar su estado.</summary>
    Task<List<DAONotificacionAdministrador>> ObtenerPendientesAsync(
        int cantidad,
        CancellationToken cancellationToken);

    /// <summary>Devuelve a pendiente las que una parada anterior dejó en en_proceso.</summary>
    Task<int> RecuperarEnProcesoAsync(CancellationToken cancellationToken);

    void MarcarEnProceso(DAONotificacionAdministrador notificacion);

    void MarcarEnviada(DAONotificacionAdministrador notificacion, DateTime fechaEnvio);

    void RegistrarIntentoFallido(DAONotificacionAdministrador notificacion, string error);

    void MarcarFallida(DAONotificacionAdministrador notificacion, string error);

    void MarcarPendiente(DAONotificacionAdministrador notificacion);
}
