using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.MensajeInteractivo;

public class MensajeInteractivoRepositorio : Repositorio<DAOMensajeInteractivo>, IMensajeInteractivoRepositorio
{
    public MensajeInteractivoRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
