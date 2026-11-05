using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.CampoFormularioMensaje;

public class CampoFormularioMensajeRepositorio :
    Repositorio<DAOCampoFormularioMensaje>,
    ICampoFormularioMensajeRepositorio
{
    public CampoFormularioMensajeRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
