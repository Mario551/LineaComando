namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOResultadoRecepcionWebhookInfobip
{
    public List<DTOResultadoRecepcionMensajeInfobip> Resultados { get; set; } = [];

    /// <summary>Informes de entrega procesados en la misma llamada.</summary>
    public List<DTOResultadoRecepcionInformeEntregaInfobip> Informes { get; set; } = [];
}
