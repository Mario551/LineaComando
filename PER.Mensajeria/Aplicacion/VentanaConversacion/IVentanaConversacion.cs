namespace PER.Mensajeria.Aplicacion.VentanaConversacion;

/// <summary>WhatsApp solo permite mensajes libres en las 24 h siguientes al último mensaje del cliente.</summary>
public interface IVentanaConversacion
{
    Task<EstadoVentanaConversacion> ObtenerEstadoAsync(
        long idConversacion,
        CancellationToken cancellationToken);
}

public sealed record EstadoVentanaConversacion(
    bool Abierta,
    DateTime? FechaUltimoMensajeEntrante,
    double? HorasTranscurridas);
