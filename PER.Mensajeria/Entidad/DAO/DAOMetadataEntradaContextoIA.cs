namespace PER.Mensajeria.Entidad.DAO;

public class DAOMetadataEntradaContextoIA
{
    public long ID { get; set; }
    public long IDLineaConversacion { get; set; }
    public long? IDMensaje { get; set; }
    public long? IDProcesamientoInternoMensaje { get; set; }
    public long? IDInformacionTecnicaLlamadaIA { get; set; }
    public long? IDCompactacionContextoIncorporada { get; set; }
    public long? IDArchivoMensaje { get; set; }
    public int Orden { get; set; }
    public string IDRolContextoIA { get; set; } = string.Empty;
    public string IDTipoEntradaContextoIA { get; set; } = string.Empty;
    public string? Contenido { get; set; }
    public string? ToolCallID { get; set; }
    public DateTime FechaEntrada { get; set; }
    public DateTime FechaCreacion { get; set; }
}
