using System.Globalization;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

/// <summary>
/// Mensajes que comparten uno o varios contactos.
/// </summary>
public sealed class EstrategiaAdaptacionContactoInfobip :
    IEstrategiaAdaptacionSalidaInfobip
{
    private const string TipoDatoTelefono = "telefono";
    private const string TipoDatoEmail = "email";
    private const string TipoDatoUrl = "url";
    private const string FormatoFechaNacimiento = "yyyy-MM-dd";

    public IReadOnlyCollection<string> TiposMensaje { get; } = ["contacto"];

    public DTOResultadoAdaptacionEnvioInfobip Adaptar(DTOEnvioMensajePendiente mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        if (mensaje.Mensaje.Contactos.Count == 0)
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "El mensaje de contacto no contiene contactos para enviar.");
        }

        List<DTOInfobipSharedContact> contactos = mensaje.Mensaje.Contactos
            .OrderBy(contacto => contacto.Orden)
            .Select(ConvertirContacto)
            .ToList();

        DTOInfobipEnvioContactoSolicitud cuerpo = new()
        {
            From = mensaje.Cuenta,
            To = mensaje.IdentificadorDestinatario,
            CallbackData = mensaje.IDEnvioMensaje.ToString(CultureInfo.InvariantCulture),
            Content = new DTOInfobipContenidoContacto
            {
                Contacts = contactos
            }
        };

        return ResultadoAdaptacionInfobip.Exito("/whatsapp/1/message/contact", cuerpo);
    }

    private static DTOInfobipSharedContact ConvertirContacto(DTOContactoMensaje contacto)
    {
        List<DTOInfobipContactPhone> telefonos = contacto.Datos
            .Where(dato => EsTipo(dato, TipoDatoTelefono))
            .OrderBy(dato => dato.Orden)
            .Select(dato => new DTOInfobipContactPhone
            {
                Phone = NuloSiVacio(dato.Valor),
                Type = NuloSiVacio(dato.Etiqueta),
                WaId = NuloSiVacio(dato.IdentificadorWhatsApp)
            })
            .ToList();

        List<DTOInfobipContactEmail> correos = contacto.Datos
            .Where(dato => EsTipo(dato, TipoDatoEmail))
            .OrderBy(dato => dato.Orden)
            .Select(dato => new DTOInfobipContactEmail
            {
                Email = NuloSiVacio(dato.Valor),
                Type = NuloSiVacio(dato.Etiqueta)
            })
            .ToList();

        List<DTOInfobipContactUrl> urls = contacto.Datos
            .Where(dato => EsTipo(dato, TipoDatoUrl))
            .OrderBy(dato => dato.Orden)
            .Select(dato => new DTOInfobipContactUrl
            {
                Url = NuloSiVacio(dato.Valor),
                Type = NuloSiVacio(dato.Etiqueta)
            })
            .ToList();

        List<DTOInfobipContactAddress> direcciones = contacto.Direcciones
            .OrderBy(direccion => direccion.Orden)
            .Select(direccion => new DTOInfobipContactAddress
            {
                Street = NuloSiVacio(direccion.Calle),
                City = NuloSiVacio(direccion.Ciudad),
                State = NuloSiVacio(direccion.DepartamentoEstado),
                Zip = NuloSiVacio(direccion.CodigoPostal),
                Country = NuloSiVacio(direccion.Pais),
                CountryCode = NuloSiVacio(direccion.CodigoPais),
                Type = NuloSiVacio(direccion.Etiqueta)
            })
            .ToList();

        string? nombreFormateado = NuloSiVacio(contacto.NombreFormateado);
        string? nombres = NuloSiVacio(contacto.Nombres);

        return new DTOInfobipSharedContact
        {
            Name = new DTOInfobipContactName
            {
                FormattedName = nombreFormateado ?? nombres,
                FirstName = nombres ?? nombreFormateado,
                LastName = NuloSiVacio(contacto.Apellidos)
            },
            Phones = telefonos.Count > 0 ? telefonos : null,
            Emails = correos.Count > 0 ? correos : null,
            Urls = urls.Count > 0 ? urls : null,
            Addresses = direcciones.Count > 0 ? direcciones : null,
            Org = CrearOrganizacion(contacto),
            Birthday = contacto.FechaNacimiento?.ToString(
                FormatoFechaNacimiento,
                CultureInfo.InvariantCulture)
        };
    }

    private static DTOInfobipContactOrganization? CrearOrganizacion(DTOContactoMensaje contacto)
    {
        string? empresa = NuloSiVacio(contacto.Organizacion);
        string? departamento = NuloSiVacio(contacto.Departamento);
        string? cargo = NuloSiVacio(contacto.Cargo);

        if (empresa is null && departamento is null && cargo is null)
        {
            return null;
        }

        return new DTOInfobipContactOrganization
        {
            Company = empresa,
            Department = departamento,
            Title = cargo
        };
    }

    private static bool EsTipo(DTODatoContactoMensaje dato, string tipo)
    {
        return string.Equals(dato.Tipo, tipo, StringComparison.OrdinalIgnoreCase);
    }

    private static string? NuloSiVacio(string? valor)
    {
        return string.IsNullOrWhiteSpace(valor) ? null : valor;
    }
}
