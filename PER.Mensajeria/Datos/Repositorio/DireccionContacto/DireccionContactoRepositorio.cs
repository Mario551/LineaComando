using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.DireccionContacto;

public class DireccionContactoRepositorio :
    Repositorio<DAODireccionContacto>,
    IDireccionContactoRepositorio
{
    public DireccionContactoRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
