using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Aplicacion.Notificacion;

public sealed class RegistroNotificacionAdministrador : IRegistroNotificacionAdministrador
{
    private readonly IUnitOfWork unitOfWork;

    public RegistroNotificacionAdministrador(IUnitOfWork unitOfWork)
    {
        this.unitOfWork = unitOfWork;
    }

    public async Task<long> RegistrarAsync(
        SolicitudRegistroNotificacionAdministrador solicitud,
        CancellationToken cancellationToken)
    {
        DAONotificacionAdministrador notificacion = Crear(solicitud);

        await unitOfWork.NotificacionAdministradorRepositorio.AgregarAsync(
            notificacion,
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return notificacion.ID;
    }

    internal static DAONotificacionAdministrador Crear(
        SolicitudRegistroNotificacionAdministrador solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentException.ThrowIfNullOrWhiteSpace(solicitud.Tipo);
        ArgumentException.ThrowIfNullOrWhiteSpace(solicitud.Resumen);

        return new DAONotificacionAdministrador
        {
            IDTipoNotificacionAdministrador = solicitud.Tipo,
            IDEstadoNotificacionAdministrador = EstadoNotificacionAdministradorConstante.Pendiente,
            IDConversacion = solicitud.IDConversacion,
            IDMensaje = solicitud.IDMensaje,
            Resumen = solicitud.Resumen,
            Intentos = 0,
            FechaCreacion = solicitud.FechaCreacion == default
                ? DateTime.Now
                : solicitud.FechaCreacion,
            Datos = solicitud.Datos
                .Select((dato, orden) => new DAODatoNotificacionAdministrador
                {
                    Orden = orden,
                    Clave = dato.Clave,
                    Valor = dato.Valor
                })
                .ToList()
        };
    }
}
