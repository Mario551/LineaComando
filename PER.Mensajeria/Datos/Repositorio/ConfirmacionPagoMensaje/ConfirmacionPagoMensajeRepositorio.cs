using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.ConfirmacionPagoMensaje;

public class ConfirmacionPagoMensajeRepositorio :
    Repositorio<DAOConfirmacionPagoMensaje>,
    IConfirmacionPagoMensajeRepositorio
{
    public ConfirmacionPagoMensajeRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
