namespace PER.Mensajeria.Entidad.DAO;

public class DAOPedidoMensaje
{
    public long ID { get; set; }
    public long IDMensaje { get; set; }
    public string IdentificadorCatalogo { get; set; } = string.Empty;
    public List<DAOProductoPedidoMensaje> Productos { get; set; } = [];
}
