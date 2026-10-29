using PER.Mensajeria.Core.Notificacion;

namespace PER.Mensajeria.Aplicacion.Notificacion;

/// <summary>
/// Solicitud para registrar una notificacion pendiente de entregar al administrador.
/// </summary>
public sealed class SolicitudRegistroNotificacionAdministrador
{
    public string Tipo { get; init; } = string.Empty;

    public string Resumen { get; init; } = string.Empty;

    public long? IDConversacion { get; init; }

    public long? IDMensaje { get; init; }

    public DateTime FechaCreacion { get; init; }

    /// <summary>Datos adicionales; se guardan en el orden de esta lista.</summary>
    public IReadOnlyList<DatoNotificacionAdministrador> Datos { get; init; } = [];
}
