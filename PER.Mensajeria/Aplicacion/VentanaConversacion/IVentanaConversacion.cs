namespace PER.Mensajeria.Aplicacion.VentanaConversacion;

/// <summary>
/// Comprueba si la ventana de conversacion de WhatsApp esta abierta para una
/// conversacion. WhatsApp solo permite enviar mensajes libres durante las 24 horas
/// siguientes al ultimo mensaje del cliente.
/// </summary>
public interface IVentanaConversacion
{
    /// <summary>
    /// Devuelve el estado de la ventana en el instante actual del reloj inyectado.
    /// </summary>
    Task<EstadoVentanaConversacion> ObtenerEstadoAsync(
        long idConversacion,
        CancellationToken cancellationToken);
}

/// <summary>
/// Resultado de comprobar la ventana de conversacion.
/// </summary>
public sealed record EstadoVentanaConversacion(
    bool Abierta,
    DateTime? FechaUltimoMensajeEntrante,
    double? HorasTranscurridas);
