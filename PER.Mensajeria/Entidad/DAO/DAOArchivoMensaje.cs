namespace PER.Mensajeria.Entidad.DAO;

public class DAOArchivoMensaje
{
    public long ID { get; set; }
    public long IDMensaje { get; set; }
    public string IDTipoContenidoArchivo { get; set; } = string.Empty;
    public string? NombreArchivo { get; set; }
    public long? TamanoBytes { get; set; }
    public string UbicacionArchivo { get; set; } = string.Empty;
    public string ProveedorAlmacenamiento { get; set; } = string.Empty;
    public string? IdentificadorExternoArchivo { get; set; }
    // Debe coincidir con EstadoPreparacionArchivoConstante.NoRequerido; Entidad no
    // referencia Core. Evita enviar la cadena vacia al insertar archivos salientes.
    public string IDEstadoPreparacionArchivo { get; set; } = "no_requerido";
    public string? UbicacionOrigen { get; set; }
    public int IntentosPreparacion { get; set; }
    public string? ErrorPreparacion { get; set; }
    public DateTime? FechaPreparacion { get; set; }
    public DateTime FechaCreacion { get; set; }
}
