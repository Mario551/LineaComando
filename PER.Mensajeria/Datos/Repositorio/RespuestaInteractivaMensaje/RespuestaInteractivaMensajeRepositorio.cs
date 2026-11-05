using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.RespuestaInteractivaMensaje;

public class RespuestaInteractivaMensajeRepositorio :
    Repositorio<DAORespuestaInteractivaMensaje>,
    IRespuestaInteractivaMensajeRepositorio
{
    public RespuestaInteractivaMensajeRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
