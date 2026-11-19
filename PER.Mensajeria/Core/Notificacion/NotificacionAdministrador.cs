namespace PER.Mensajeria.Core.Notificacion;

public sealed class NotificacionAdministrador
{
    public long ID { get; init; }

    public string Tipo { get; init; } = string.Empty;

    public string Resumen { get; init; } = string.Empty;

    public DateTime FechaCreacion { get; init; }

    public long? IDConversacion { get; init; }

    public long? IDMensaje { get; init; }

    public IReadOnlyList<DatoNotificacionAdministrador> Datos { get; init; } = [];
}
