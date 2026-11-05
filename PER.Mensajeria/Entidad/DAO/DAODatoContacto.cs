namespace PER.Mensajeria.Entidad.DAO;

public class DAODatoContacto
{
    public long ID { get; set; }
    public long IDContacto { get; set; }
    public string IDTipoDatoContacto { get; set; } = string.Empty;
    public int Orden { get; set; }
    public string? Etiqueta { get; set; }
    public string Valor { get; set; } = string.Empty;
    public string? IdentificadorWhatsapp { get; set; }
}
