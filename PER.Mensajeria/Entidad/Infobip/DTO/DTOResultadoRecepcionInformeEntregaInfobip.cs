namespace PER.Mensajeria.Entidad.Infobip.DTO;

public class DTOResultadoRecepcionInformeEntregaInfobip
{
    public string MessageId { get; set; } = string.Empty;
    public long IDInformeEntregaInfobip { get; set; }
    public string Estado { get; set; } = string.Empty;
    public bool Registrado { get; set; }
    public bool Ignorado { get; set; }
    public long? IDEnvioMensaje { get; set; }
    public string? EstadoEnvioMensaje { get; set; }
    public string? Error { get; set; }
}
