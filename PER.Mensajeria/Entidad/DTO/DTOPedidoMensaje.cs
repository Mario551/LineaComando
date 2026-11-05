namespace PER.Mensajeria.Entidad.DTO;

public class DTOPedidoMensaje
{
    public string IdentificadorCatalogo { get; set; } = string.Empty;
    public List<DTOProductoPedidoMensaje> Productos { get; set; } = [];
}
