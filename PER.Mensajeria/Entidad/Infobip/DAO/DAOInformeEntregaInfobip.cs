namespace PER.Mensajeria.Entidad.Infobip.DAO;

public class DAOInformeEntregaInfobip
{
    public long ID { get; set; }
    public string MessageIDInfobip { get; set; } = string.Empty;
    public long? IDIntentoEnvioMensajeInfobip { get; set; }
    public int IDEstadoInfobip { get; set; }
    public string EstadoInfobip { get; set; } = string.Empty;
    public int IDGrupoEstadoInfobip { get; set; }
    public string GrupoEstadoInfobip { get; set; } = string.Empty;
    public string? DescripcionEstadoInfobip { get; set; }
    public int? IDErrorInfobip { get; set; }
    public string? ErrorInfobip { get; set; }
    public string? DescripcionErrorInfobip { get; set; }
    public string? GrupoErrorInfobip { get; set; }
    public bool? ErrorPermanente { get; set; }
    public DateTime? EnviadoEn { get; set; }
    public DateTime? FinalizadoEn { get; set; }
    public string? CallbackData { get; set; }
    public string? Destinatario { get; set; }
    public string? Canal { get; set; }
    public DateTime FechaRecepcion { get; set; }
}
