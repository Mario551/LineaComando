using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.AutenticacionMensaje;

public class AutenticacionMensajeRepositorio :
    Repositorio<DAOAutenticacionMensaje>,
    IAutenticacionMensajeRepositorio
{
    public AutenticacionMensajeRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
