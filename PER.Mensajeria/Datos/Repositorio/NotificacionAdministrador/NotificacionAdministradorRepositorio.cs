using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.NotificacionAdministrador;

public class NotificacionAdministradorRepositorio :
    Repositorio<DAONotificacionAdministrador>,
    INotificacionAdministradorRepositorio
{
    private const string EstadoPendiente = "pendiente";
    private const string EstadoEnProceso = "en_proceso";
    private const string EstadoEnviada = "enviada";
    private const string EstadoFallida = "fallida";

    public NotificacionAdministradorRepositorio(MensajeriaContextoDB contexto)
        : base(contexto)
    {
    }

    public Task<List<DAONotificacionAdministrador>> ObtenerPendientesAsync(
        int cantidad,
        CancellationToken cancellationToken)
    {
        if (cantidad <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cantidad),
                cantidad,
                "La cantidad de notificaciones debe ser mayor que cero.");
        }

        return Get()
            .Where(notificacion =>
                notificacion.IDEstadoNotificacionAdministrador == EstadoPendiente)
            .OrderBy(notificacion => notificacion.FechaCreacion)
            .ThenBy(notificacion => notificacion.ID)
            .Take(cantidad)
            .Include(notificacion => notificacion.Datos)
            .ToListAsync(cancellationToken);
    }

    public Task<int> RecuperarEnProcesoAsync(CancellationToken cancellationToken)
    {
        return Get()
            .Where(notificacion =>
                notificacion.IDEstadoNotificacionAdministrador == EstadoEnProceso)
            .ExecuteUpdateAsync(
                actualizacion => actualizacion.SetProperty(
                    notificacion => notificacion.IDEstadoNotificacionAdministrador,
                    EstadoPendiente),
                cancellationToken);
    }

    public void MarcarEnProceso(DAONotificacionAdministrador notificacion)
    {
        ArgumentNullException.ThrowIfNull(notificacion);
        notificacion.IDEstadoNotificacionAdministrador = EstadoEnProceso;
    }

    public void MarcarEnviada(
        DAONotificacionAdministrador notificacion,
        DateTime fechaEnvio)
    {
        ArgumentNullException.ThrowIfNull(notificacion);
        notificacion.IDEstadoNotificacionAdministrador = EstadoEnviada;
        notificacion.FechaEnvio = fechaEnvio;
        notificacion.UltimoError = null;
    }

    public void RegistrarIntentoFallido(
        DAONotificacionAdministrador notificacion,
        string error)
    {
        ArgumentNullException.ThrowIfNull(notificacion);
        notificacion.Intentos++;
        notificacion.UltimoError = error;
    }

    public void MarcarFallida(
        DAONotificacionAdministrador notificacion,
        string error)
    {
        ArgumentNullException.ThrowIfNull(notificacion);
        notificacion.IDEstadoNotificacionAdministrador = EstadoFallida;
        notificacion.FechaEnvio = null;
        notificacion.UltimoError = error;
    }

    public void MarcarPendiente(DAONotificacionAdministrador notificacion)
    {
        ArgumentNullException.ThrowIfNull(notificacion);
        notificacion.IDEstadoNotificacionAdministrador = EstadoPendiente;
        notificacion.FechaEnvio = null;
    }
}
