namespace PER.Mensajeria.Entidad.DAO;

public class DAONotificacionAdministrador
{
    public long ID { get; set; }
    public string IDTipoNotificacionAdministrador { get; set; } = string.Empty;
    public string IDEstadoNotificacionAdministrador { get; set; } = string.Empty;
    public long? IDConversacion { get; set; }
    public long? IDMensaje { get; set; }
    public string Resumen { get; set; } = string.Empty;
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaEnvio { get; set; }
    public List<DAODatoNotificacionAdministrador> Datos { get; set; } = [];
}
