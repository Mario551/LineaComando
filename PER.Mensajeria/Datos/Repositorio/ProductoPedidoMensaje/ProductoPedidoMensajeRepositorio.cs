using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.ProductoPedidoMensaje;

public class ProductoPedidoMensajeRepositorio :
    Repositorio<DAOProductoPedidoMensaje>,
    IProductoPedidoMensajeRepositorio
{
    public ProductoPedidoMensajeRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
