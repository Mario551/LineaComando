namespace PER.Mensajeria.Entidad.DAO;

public class DAOProductoPedidoMensaje
{
    public long ID { get; set; }
    public long IDPedidoMensaje { get; set; }
    public int Orden { get; set; }
    public string IdentificadorProducto { get; set; } = string.Empty;
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public string Moneda { get; set; } = string.Empty;
}
