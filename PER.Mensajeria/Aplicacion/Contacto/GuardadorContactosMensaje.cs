namespace PER.Mensajeria.Aplicacion.Contacto;

using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

/// <summary>
/// Guarda los contactos de un mensaje en las tablas compartidas de contactos.
/// Lo usan tanto la entrada como la salida para no duplicar el alta.
/// </summary>
public static class GuardadorContactosMensaje
{
    public static async Task GuardarAsync(
        IUnitOfWork unitOfWork,
        long idMensaje,
        IEnumerable<DTOContactoMensaje> contactos,
        CancellationToken cancellationToken)
    {
        foreach (DTOContactoMensaje contactoDto in contactos.OrderBy(contacto => contacto.Orden))
        {
            DAOContacto contacto = Crear(idMensaje, contactoDto);
            await unitOfWork.ContactoRepositorio.AgregarAsync(contacto, cancellationToken);
        }
    }

    public static DAOContacto Crear(long idMensaje, DTOContactoMensaje contactoDto)
    {
        return new DAOContacto
        {
            IDMensaje = idMensaje,
            Orden = contactoDto.Orden,
            NombreFormateado = contactoDto.NombreFormateado,
            Nombres = contactoDto.Nombres,
            Apellidos = contactoDto.Apellidos,
            Organizacion = contactoDto.Organizacion,
            Departamento = contactoDto.Departamento,
            Cargo = contactoDto.Cargo,
            FechaNacimiento = contactoDto.FechaNacimiento,
            Datos = contactoDto.Datos
                .OrderBy(dato => dato.Orden)
                .Select(dato => new DAODatoContacto
                {
                    IDTipoDatoContacto = dato.Tipo,
                    Orden = dato.Orden,
                    Etiqueta = dato.Etiqueta,
                    Valor = dato.Valor,
                    IdentificadorWhatsapp = dato.IdentificadorWhatsApp
                })
                .ToList(),
            Direcciones = contactoDto.Direcciones
                .OrderBy(direccion => direccion.Orden)
                .Select(direccion => new DAODireccionContacto
                {
                    Orden = direccion.Orden,
                    Etiqueta = direccion.Etiqueta,
                    Calle = direccion.Calle,
                    Ciudad = direccion.Ciudad,
                    DepartamentoEstado = direccion.DepartamentoEstado,
                    CodigoPostal = direccion.CodigoPostal,
                    Pais = direccion.Pais,
                    CodigoPais = direccion.CodigoPais
                })
                .ToList()
        };
    }
}
