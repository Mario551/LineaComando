using System.Globalization;
using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;

/// <summary>
/// Protocolo de los mensajes que comparten uno o varios contactos.
/// </summary>
public sealed class EstrategiaLecturaContactoMensajeSaliente :
    IEstrategiaLecturaMensajeSaliente
{
    private const string EtiquetaCelular = "CELL";
    private const string EtiquetaPrincipal = "MAIN";
    private const string EtiquetaIphone = "IPHONE";
    private const string EtiquetaCasa = "HOME";
    private const string EtiquetaTrabajo = "WORK";
    private const string FormatoFechaNacimiento = "yyyy-MM-dd";

    private static readonly HashSet<string> EtiquetasTelefono = new(
        [EtiquetaCelular, EtiquetaPrincipal, EtiquetaIphone, EtiquetaCasa, EtiquetaTrabajo],
        StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> EtiquetasDato = new(
        [EtiquetaCasa, EtiquetaTrabajo],
        StringComparer.OrdinalIgnoreCase);

    public string TipoMensaje => TipoMensajeConstante.Contacto;

    public string DescripcionProtocolo =>
        "{\"tipoMensaje\":\"contacto\",\"contactos\":[{\"nombreFormateado\":"
        + "\"Ana Perez\",\"nombres\":\"Ana\"}]}. "
        + "Se requiere al menos un contacto con 'nombreFormateado' y 'nombres'. "
        + "Apellidos, organizacion, departamento, cargo, fechaNacimiento "
        + "(YYYY-MM-DD), telefonos, emails, urls y direcciones son opcionales. "
        + "Etiquetas de telefono: CELL, MAIN, IPHONE, HOME o WORK; de email, URL "
        + "y direccion: HOME o WORK.";

    public ResultadoLecturaMensajeSaliente Leer(JsonElement mensaje)
    {
        List<string> errores = [];
        List<DTOContactoMensaje> contactosLeidos = [];

        if (!JsonMensajeSaliente.TryLeerArreglo(mensaje, "contactos", out JsonElement contactos))
        {
            errores.Add("El campo 'contactos' es obligatorio.");
        }
        else if (contactos.GetArrayLength() == 0)
        {
            errores.Add("Se requiere al menos un contacto.");
        }
        else
        {
            int indice = 0;
            foreach (JsonElement contacto in contactos.EnumerateArray())
            {
                contactosLeidos.Add(LeerContacto(contacto, indice++, errores));
            }
        }

        if (errores.Count > 0)
        {
            return ResultadoLecturaMensajeSaliente.Invalido(errores);
        }

        return ResultadoLecturaMensajeSaliente.Valido(new MensajeSalienteContexto
        {
            TipoMensaje = TipoMensaje,
            FechaMensaje = DateTime.Now,
            Contactos = contactosLeidos
        });
    }

    private static DTOContactoMensaje LeerContacto(
        JsonElement contacto,
        int indice,
        List<string> errores)
    {
        string ruta = $"contactos[{indice}]";
        string? nombreFormateado = JsonMensajeSaliente.LeerTexto(
            contacto,
            "nombreFormateado");
        string? nombres = JsonMensajeSaliente.LeerTexto(contacto, "nombres");

        if (string.IsNullOrWhiteSpace(nombreFormateado))
        {
            errores.Add($"El campo '{ruta}.nombreFormateado' es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(nombres))
        {
            errores.Add($"El campo '{ruta}.nombres' es obligatorio.");
        }

        DTOContactoMensaje resultado = new()
        {
            Orden = indice + 1,
            NombreFormateado = nombreFormateado,
            Nombres = nombres,
            Apellidos = JsonMensajeSaliente.LeerTexto(contacto, "apellidos"),
            Organizacion = JsonMensajeSaliente.LeerTexto(contacto, "organizacion"),
            Departamento = JsonMensajeSaliente.LeerTexto(contacto, "departamento"),
            Cargo = JsonMensajeSaliente.LeerTexto(contacto, "cargo"),
            FechaNacimiento = LeerFechaNacimiento(contacto, ruta, errores)
        };

        LeerTelefonos(contacto, ruta, resultado.Datos, errores);
        LeerEmails(contacto, ruta, resultado.Datos, errores);
        LeerUrls(contacto, ruta, resultado.Datos, errores);
        LeerDirecciones(contacto, ruta, resultado.Direcciones, errores);

        return resultado;
    }

    private static DateOnly? LeerFechaNacimiento(
        JsonElement contacto,
        string ruta,
        List<string> errores)
    {
        string? fecha = JsonMensajeSaliente.LeerTexto(contacto, "fechaNacimiento");
        if (string.IsNullOrWhiteSpace(fecha))
        {
            return null;
        }

        if (!DateOnly.TryParseExact(
            fecha,
            FormatoFechaNacimiento,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out DateOnly resultado))
        {
            errores.Add(
                $"El campo '{ruta}.fechaNacimiento' debe usar el formato "
                + $"{FormatoFechaNacimiento}.");
            return null;
        }

        return resultado;
    }

    private static void LeerTelefonos(
        JsonElement contacto,
        string ruta,
        List<DTODatoContactoMensaje> datos,
        List<string> errores)
    {
        if (!JsonMensajeSaliente.TryLeerArreglo(contacto, "telefonos", out JsonElement telefonos))
        {
            return;
        }

        int indice = 0;
        foreach (JsonElement telefono in telefonos.EnumerateArray())
        {
            string rutaTelefono = $"{ruta}.telefonos[{indice++}]";
            string? numero = JsonMensajeSaliente.LeerTexto(telefono, "numero");
            if (string.IsNullOrWhiteSpace(numero))
            {
                errores.Add($"El campo '{rutaTelefono}.numero' es obligatorio.");
            }

            string? etiqueta = JsonMensajeSaliente.LeerTexto(telefono, "etiqueta");
            ValidarEtiqueta(
                etiqueta,
                EtiquetasTelefono,
                $"{rutaTelefono}.etiqueta",
                errores);

            datos.Add(new DTODatoContactoMensaje
            {
                Tipo = TipoDatoContactoConstante.Telefono,
                Orden = datos.Count + 1,
                Etiqueta = etiqueta,
                Valor = numero ?? string.Empty,
                IdentificadorWhatsApp = JsonMensajeSaliente.LeerTexto(
                    telefono,
                    "idWhatsApp")
            });
        }
    }

    private static void LeerEmails(
        JsonElement contacto,
        string ruta,
        List<DTODatoContactoMensaje> datos,
        List<string> errores)
    {
        if (!JsonMensajeSaliente.TryLeerArreglo(contacto, "emails", out JsonElement emails))
        {
            return;
        }

        int indice = 0;
        foreach (JsonElement email in emails.EnumerateArray())
        {
            string rutaEmail = $"{ruta}.emails[{indice++}]";
            string? valor = JsonMensajeSaliente.LeerTexto(email, "email");
            if (string.IsNullOrWhiteSpace(valor))
            {
                errores.Add($"El campo '{rutaEmail}.email' es obligatorio.");
            }

            string? etiqueta = JsonMensajeSaliente.LeerTexto(email, "etiqueta");
            ValidarEtiqueta(
                etiqueta,
                EtiquetasDato,
                $"{rutaEmail}.etiqueta",
                errores);

            datos.Add(new DTODatoContactoMensaje
            {
                Tipo = TipoDatoContactoConstante.Email,
                Orden = datos.Count + 1,
                Etiqueta = etiqueta,
                Valor = valor ?? string.Empty
            });
        }
    }

    private static void LeerUrls(
        JsonElement contacto,
        string ruta,
        List<DTODatoContactoMensaje> datos,
        List<string> errores)
    {
        if (!JsonMensajeSaliente.TryLeerArreglo(contacto, "urls", out JsonElement urls))
        {
            return;
        }

        int indice = 0;
        foreach (JsonElement url in urls.EnumerateArray())
        {
            string rutaUrl = $"{ruta}.urls[{indice++}]";
            string? valor = JsonMensajeSaliente.LeerTexto(url, "url");
            if (string.IsNullOrWhiteSpace(valor))
            {
                errores.Add($"El campo '{rutaUrl}.url' es obligatorio.");
            }

            string? etiqueta = JsonMensajeSaliente.LeerTexto(url, "etiqueta");
            ValidarEtiqueta(
                etiqueta,
                EtiquetasDato,
                $"{rutaUrl}.etiqueta",
                errores);

            datos.Add(new DTODatoContactoMensaje
            {
                Tipo = TipoDatoContactoConstante.Url,
                Orden = datos.Count + 1,
                Etiqueta = etiqueta,
                Valor = valor ?? string.Empty
            });
        }
    }

    private static void LeerDirecciones(
        JsonElement contacto,
        string ruta,
        List<DTODireccionContactoMensaje> direcciones,
        List<string> errores)
    {
        if (!JsonMensajeSaliente.TryLeerArreglo(
            contacto,
            "direcciones",
            out JsonElement arreglo))
        {
            return;
        }

        int indice = 0;
        foreach (JsonElement direccion in arreglo.EnumerateArray())
        {
            string rutaDireccion = $"{ruta}.direcciones[{indice++}]";
            string? etiqueta = JsonMensajeSaliente.LeerTexto(direccion, "etiqueta");
            ValidarEtiqueta(
                etiqueta,
                EtiquetasDato,
                $"{rutaDireccion}.etiqueta",
                errores);

            direcciones.Add(new DTODireccionContactoMensaje
            {
                Orden = direcciones.Count + 1,
                Etiqueta = etiqueta,
                Calle = JsonMensajeSaliente.LeerTexto(direccion, "calle"),
                Ciudad = JsonMensajeSaliente.LeerTexto(direccion, "ciudad"),
                DepartamentoEstado = JsonMensajeSaliente.LeerTexto(
                    direccion,
                    "departamentoEstado"),
                CodigoPostal = JsonMensajeSaliente.LeerTexto(
                    direccion,
                    "codigoPostal"),
                Pais = JsonMensajeSaliente.LeerTexto(direccion, "pais"),
                CodigoPais = JsonMensajeSaliente.LeerTexto(
                    direccion,
                    "codigoPais")
            });
        }
    }

    private static void ValidarEtiqueta(
        string? etiqueta,
        IReadOnlySet<string> permitidas,
        string ruta,
        List<string> errores)
    {
        if (string.IsNullOrWhiteSpace(etiqueta))
        {
            return;
        }

        if (!permitidas.Contains(etiqueta))
        {
            errores.Add(
                $"La etiqueta '{etiqueta}' de '{ruta}' no es valida. "
                + $"Valores permitidos: {string.Join(", ", permitidas)}.");
        }
    }
}
