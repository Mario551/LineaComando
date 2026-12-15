namespace PER.Mensajeria.Entidad.DAO;

public class DAOElementoMultimediaContexto
{
    public long ID { get; set; }
    public long IDMetadataEntradaContextoIA { get; set; }
    public int Orden { get; set; }
    public string Identificador { get; set; } = string.Empty;
    public string TipoMensaje { get; set; } = string.Empty;
    public string Mime { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string Proveedor { get; set; } = string.Empty;
    public string Clave { get; set; } = string.Empty;
    public string? NombreArchivo { get; set; }
    public long? TamanoBytes { get; set; }
    public string? Pie { get; set; }
    public DateTime? VigenteHasta { get; set; }
}
