using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Datos.Repositorio.Infobip;

public class InformeEntregaInfobipRepositorio :
    Repositorio<DAOInformeEntregaInfobip>,
    IInformeEntregaInfobipRepositorio
{
    public InformeEntregaInfobipRepositorio(MensajeriaContextoDB contexto)
        : base(contexto)
    {
    }
}
