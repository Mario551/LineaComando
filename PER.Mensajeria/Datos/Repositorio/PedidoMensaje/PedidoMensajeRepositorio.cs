using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.PedidoMensaje;

public class PedidoMensajeRepositorio : Repositorio<DAOPedidoMensaje>, IPedidoMensajeRepositorio
{
    public PedidoMensajeRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
