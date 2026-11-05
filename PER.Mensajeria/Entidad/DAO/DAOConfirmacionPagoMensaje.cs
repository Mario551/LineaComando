namespace PER.Mensajeria.Entidad.DAO;

public class DAOConfirmacionPagoMensaje
{
    public long ID { get; set; }
    public long IDMensaje { get; set; }
    public string Referencia { get; set; } = string.Empty;
    public string? IdentificadorPago { get; set; }
    public string Estado { get; set; } = string.Empty;
    public decimal Importe { get; set; }
    public string Moneda { get; set; } = string.Empty;
    public string IdentificadorTransaccion { get; set; } = string.Empty;
    public string TipoTransaccion { get; set; } = string.Empty;
}
