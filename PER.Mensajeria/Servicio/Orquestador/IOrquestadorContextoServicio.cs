using PER.Mensajeria.Aplicacion.ColaMensajeria.Entrada;

namespace PER.Mensajeria.Servicio.Orquestador;

public interface IOrquestadorContextoServicio : IAsyncDisposable
{
    Task EncolarAsync(EventoMensajeriaEntrada eventoMensajeria, CancellationToken cancellationToken);

    /// <summary>
    /// Entrega en bloque los eventos recuperados de la base al arrancar. Los agrupa por
    /// conversacion y los deposita completos en el procesador correspondiente antes de
    /// notificar el cambio, de modo que un lote interrumpido se reconstruya entero.
    /// </summary>
    Task EncolarRehidratadosAsync(
        IReadOnlyList<EventoMensajeriaEntrada> eventosMensajeria,
        CancellationToken cancellationToken);
}
