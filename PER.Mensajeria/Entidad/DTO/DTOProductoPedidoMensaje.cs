namespace PER.Mensajeria.Entidad.DTO;

public class DTOProductoPedidoMensaje
{
    public int Orden { get; set; }
    public string IdentificadorProducto { get; set; } = string.Empty;
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public string Moneda { get; set; } = string.Empty;
}
