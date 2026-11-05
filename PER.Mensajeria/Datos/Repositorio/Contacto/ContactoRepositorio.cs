using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.Contacto;

public class ContactoRepositorio : Repositorio<DAOContacto>, IContactoRepositorio
{
    public ContactoRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
