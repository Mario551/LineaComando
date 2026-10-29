namespace PER.Mensajeria.Core.Notificacion;

/// <summary>
/// Notificacion que el orquestador entrega al host para avisar al administrador.
/// </summary>
public sealed class NotificacionAdministrador
{
    /// <summary>
    /// Identificador de la notificacion. La entrega es al menos una vez, por lo que
    /// la pasarela puede recibir el mismo <see cref="ID"/> mas de una vez y debe
    /// descartar las repeticiones si necesita exactitud.
    /// </summary>
    public long ID { get; init; }

    public string Tipo { get; init; } = string.Empty;

    public string Resumen { get; init; } = string.Empty;

    public DateTime FechaCreacion { get; init; }

    public long? IDConversacion { get; init; }

    public long? IDMensaje { get; init; }

    /// <summary>Datos adicionales en el orden en que se registraron.</summary>
    public IReadOnlyList<DatoNotificacionAdministrador> Datos { get; init; } = [];
}
