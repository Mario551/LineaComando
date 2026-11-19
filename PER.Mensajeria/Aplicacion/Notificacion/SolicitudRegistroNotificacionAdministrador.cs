using PER.Mensajeria.Core.Notificacion;

namespace PER.Mensajeria.Aplicacion.Notificacion;

public sealed class SolicitudRegistroNotificacionAdministrador
{
    public string Tipo { get; init; } = string.Empty;

    public string Resumen { get; init; } = string.Empty;

    public long? IDConversacion { get; init; }

    public long? IDMensaje { get; init; }

    public DateTime FechaCreacion { get; init; }

    /// <summary>Se guardan en este orden.</summary>
    public IReadOnlyList<DatoNotificacionAdministrador> Datos { get; init; } = [];
}
