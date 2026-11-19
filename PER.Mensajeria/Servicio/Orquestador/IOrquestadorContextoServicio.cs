using PER.Mensajeria.Aplicacion.ColaMensajeria.Entrada;

namespace PER.Mensajeria.Servicio.Orquestador;

public interface IOrquestadorContextoServicio : IAsyncDisposable
{
    Task EncolarAsync(EventoMensajeriaEntrada eventoMensajeria, CancellationToken cancellationToken);

    /// <summary>Deposita cada conversación completa antes de notificar, para que un lote interrumpido se reconstruya entero.</summary>
    Task EncolarRehidratadosAsync(
        IReadOnlyList<EventoMensajeriaEntrada> eventosMensajeria,
        CancellationToken cancellationToken);
}
