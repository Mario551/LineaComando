using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Convierte un mensaje <c>CONTACT</c> de Infobip en uno o varios contactos
/// genericos con sus datos y direcciones.
/// </summary>
public class ConversionContactoInfobip : IEstrategiaConversionMensajeInfobip
{
    public IReadOnlyCollection<string> TiposInfobip { get; } = ["CONTACT"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        ICollection<SharedContactInfobip>? contactos =
            mensaje.ContactMessageInfobip?.SharedContactsInfobip;

        if (contactos is null || contactos.Count == 0)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion CONTACT no contiene contactos.");
        }

        List<DTOContactoMensaje> convertidos = contactos
            .OrderBy(contacto => contacto.ContactIndex)
            .Select((contacto, indice) => ConvertirContacto(contacto, indice + 1))
            .ToList();

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensajeConstante.Contacto,
                ConstruirContenido(convertidos),
                [],
                contactos: convertidos));
    }

    private static DTOContactoMensaje ConvertirContacto(
        SharedContactInfobip origen,
        int orden)
    {
        string? nombres = Unir(origen.FirstName, origen.MiddleName);

        return new DTOContactoMensaje
        {
            Orden = orden,
            NombreFormateado = origen.FormattedName,
            Nombres = nombres,
            Apellidos = origen.LastName,
            Organizacion = origen.Company,
            Departamento = origen.Department,
            Cargo = origen.Title,
            FechaNacimiento = origen.Birthday,
            Datos = ConvertirDatos(origen),
            Direcciones = origen.ContactAddressesInfobip
                .OrderBy(direccion => direccion.AddressIndex)
                .Select((direccion, indice) => ConvertirDireccion(direccion, indice + 1))
                .ToList()
        };
    }

    private static List<DTODatoContactoMensaje> ConvertirDatos(
        SharedContactInfobip origen)
    {
        List<DTODatoContactoMensaje> datos = [];

        foreach (ContactPhoneInfobip telefono in origen.ContactPhonesInfobip
            .OrderBy(telefono => telefono.PhoneIndex))
        {
            Agregar(
                datos,
                TipoDatoContactoConstante.Telefono,
                telefono.Phone,
                telefono.Type,
                telefono.WaId);
        }

        foreach (ContactEmailInfobip correo in origen.ContactEmailsInfobip
            .OrderBy(correo => correo.EmailIndex))
        {
            Agregar(
                datos,
                TipoDatoContactoConstante.Email,
                correo.Email,
                correo.Type,
                null);
        }

        foreach (ContactUrlInfobip url in origen.ContactUrlsInfobip
            .OrderBy(url => url.UrlIndex))
        {
            Agregar(
                datos,
                TipoDatoContactoConstante.Url,
                url.Url,
                url.Type,
                null);
        }

        return datos;
    }

    private static void Agregar(
        List<DTODatoContactoMensaje> datos,
        string tipo,
        string? valor,
        string? etiqueta,
        string? identificadorWhatsApp)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return;
        }

        datos.Add(new DTODatoContactoMensaje
        {
            Tipo = tipo,
            Orden = datos.Count + 1,
            Etiqueta = etiqueta,
            Valor = valor,
            IdentificadorWhatsApp = identificadorWhatsApp
        });
    }

    private static DTODireccionContactoMensaje ConvertirDireccion(
        ContactAddressInfobip origen,
        int orden)
    {
        return new DTODireccionContactoMensaje
        {
            Orden = orden,
            Etiqueta = origen.Type,
            Calle = origen.Street,
            Ciudad = origen.City,
            DepartamentoEstado = origen.State,
            CodigoPostal = origen.Zip,
            Pais = origen.Country,
            CodigoPais = origen.CountryCode
        };
    }

    private static string? ConstruirContenido(IReadOnlyList<DTOContactoMensaje> contactos)
    {
        List<string> nombres = [];

        foreach (DTOContactoMensaje contacto in contactos)
        {
            string? nombre = !string.IsNullOrWhiteSpace(contacto.NombreFormateado)
                ? contacto.NombreFormateado
                : Unir(contacto.Nombres, contacto.Apellidos);

            if (!string.IsNullOrWhiteSpace(nombre))
            {
                nombres.Add(nombre);
            }
        }

        return nombres.Count == 0
            ? null
            : string.Join(", ", nombres);
    }

    private static string? Unir(params string?[] valores)
    {
        string[] presentes = valores
            .Where(valor => !string.IsNullOrWhiteSpace(valor))
            .Select(valor => valor!)
            .ToArray();

        return presentes.Length == 0
            ? null
            : string.Join(" ", presentes);
    }
}
