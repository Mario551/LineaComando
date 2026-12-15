using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Repositorio;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Repositorio.ElementoMultimediaContexto;

public class ElementoMultimediaContextoRepositorio
    : Repositorio<DAOElementoMultimediaContexto>, IElementoMultimediaContextoRepositorio
{
    public ElementoMultimediaContextoRepositorio(MensajeriaContextoDB contexto) : base(contexto)
    {
    }
}
