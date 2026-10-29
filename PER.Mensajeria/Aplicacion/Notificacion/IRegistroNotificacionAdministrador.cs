namespace PER.Mensajeria.Aplicacion.Notificacion;

/// <summary>
/// Registra notificaciones al administrador dentro de la unidad de trabajo en curso.
/// No inicia ni confirma una transaccion propia: si el productor esta dentro de una
/// transaccion, la notificacion se confirma o se revierte junto con el resto.
/// </summary>
public interface IRegistroNotificacionAdministrador
{
    /// <summary>Agrega una notificacion pendiente con sus datos y devuelve su identificador.</summary>
    Task<long> RegistrarAsync(
        SolicitudRegistroNotificacionAdministrador solicitud,
        CancellationToken cancellationToken);
}
