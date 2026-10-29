namespace PER.Mensajeria.Entidad.DAO;

public class DAODatoNotificacionAdministrador
{
    public long ID { get; set; }
    public long IDNotificacionAdministrador { get; set; }
    public int Orden { get; set; }
    public string Clave { get; set; } = string.Empty;
    public string Valor { get; set; } = string.Empty;
}
