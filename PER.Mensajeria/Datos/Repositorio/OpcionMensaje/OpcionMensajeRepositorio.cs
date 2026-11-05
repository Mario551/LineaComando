using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.OpcionMensaje;

public class OpcionMensajeRepositorio : Repositorio<DAOOpcionMensaje>, IOpcionMensajeRepositorio
{
    public OpcionMensajeRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
