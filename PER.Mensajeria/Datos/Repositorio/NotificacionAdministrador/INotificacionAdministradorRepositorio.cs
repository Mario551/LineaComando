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

    /// <summary>Las más antiguas por fecha_creacion; solo los identificadores, cada una se procesa en su propio contexto.</summary>
    Task<List<long>> ObtenerIDsPendientesAsync(int cantidad, CancellationToken cancellationToken);

    /// <summary>Pasa de pendiente a en_proceso con un UPDATE condicional; false si ya no estaba pendiente.</summary>
    Task<bool> ReservarAsync(long id, CancellationToken cancellationToken);

    /// <summary>Devuelve a pendiente una notificación en_proceso cuyo resultado no se pudo guardar.</summary>
    Task<bool> LiberarReservaAsync(long id, CancellationToken cancellationToken);

    void MarcarEnviada(DAONotificacionAdministrador notificacion, DateTime fechaEnvio);

    void RegistrarIntentoFallido(DAONotificacionAdministrador notificacion, string error);

    void MarcarFallida(DAONotificacionAdministrador notificacion, string error);

    void MarcarPendiente(DAONotificacionAdministrador notificacion);
}
