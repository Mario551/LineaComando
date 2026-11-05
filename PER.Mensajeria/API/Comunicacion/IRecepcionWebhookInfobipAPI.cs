namespace PER.Mensajeria.API.Comunicacion;

using PER.Mensajeria.Entidad.Infobip.DTO;

public interface IRecepcionWebhookInfobipAPI
{
    Task<DTOResultadoRecepcionWebhookInfobip> RecibirAsync(
        DTOInfobipWebhook webhook,
        CancellationToken cancellationToken);

    /// <summary>
    /// Recibe el cuerpo JSON crudo del webhook de Infobip, que puede contener mensajes
    /// entrantes o informes de entrega, y lo enruta al camino correspondiente.
    /// </summary>
    Task<DTOResultadoRecepcionWebhookInfobip> RecibirJsonAsync(
        string cuerpoJson,
        CancellationToken cancellationToken);
}
