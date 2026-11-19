namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOResultadoRecepcionWebhookInfobip
{
    public List<DTOResultadoRecepcionMensajeInfobip> Resultados { get; set; } = [];

    public List<DTOResultadoRecepcionInformeEntregaInfobip> Informes { get; set; } = [];
}
