using Microsoft.Extensions.Logging;
using PER.Mensajeria.Core.Notificacion;

namespace PER.Mensajeria.Aplicacion.Notificacion;

/// <summary>
/// Pasarela por defecto: deja la notificacion en el log como advertencia. Se usa
/// cuando el host no registra su propia <see cref="IPasarelaNotificacionAdministrador"/>.
/// </summary>
public sealed class PasarelaNotificacionAdministradorLog : IPasarelaNotificacionAdministrador
{
    private readonly ILogger<PasarelaNotificacionAdministradorLog> logger;

    public PasarelaNotificacionAdministradorLog(
        ILogger<PasarelaNotificacionAdministradorLog> logger)
    {
        this.logger = logger;
    }

    public Task EnviarAsync(NotificacionAdministrador notificacion, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(notificacion);
        ct.ThrowIfCancellationRequested();

        string datos = string.Join(
            "; ",
            notificacion.Datos.Select(dato => $"{dato.Clave}={dato.Valor}"));

        logger.LogWarning(
            "Notificacion al administrador. ID={ID}, Tipo={Tipo}, Resumen={Resumen}, Datos={Datos}",
            notificacion.ID,
            notificacion.Tipo,
            notificacion.Resumen,
            datos);

        return Task.CompletedTask;
    }
}
