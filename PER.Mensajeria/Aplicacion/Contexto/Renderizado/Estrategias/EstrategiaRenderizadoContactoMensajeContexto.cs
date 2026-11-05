using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Describe los contactos compartidos: nombre, datos de contacto con su
/// etiqueta y direcciones.
/// </summary>
public sealed class EstrategiaRenderizadoContactoMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    private const string SeparadorContactos = "; ";
    private const string SeparadorPartes = " · ";

    public IReadOnlyCollection<string> TiposMensaje { get; } = [TipoMensajeConstante.Contacto];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        List<string> contactos = mensaje.Contactos
            .OrderBy(contacto => contacto.Orden)
            .Select(DescribirContacto)
            .Where(descripcion => !string.IsNullOrWhiteSpace(descripcion))
            .Select(descripcion => descripcion!)
            .ToList();

        if (contactos.Count == 0)
        {
            return "Compartió el contacto";
        }

        return $"Compartió el contacto: {string.Join(SeparadorContactos, contactos)}";
    }

    private static string? DescribirContacto(DTOContactoMensaje contacto)
    {
        List<string> partes = [];

        string? nombre = ObtenerNombre(contacto);
        if (!string.IsNullOrWhiteSpace(nombre))
        {
            partes.Add(nombre);
        }

        foreach (DTODatoContactoMensaje dato in contacto.Datos.OrderBy(dato => dato.Orden))
        {
            string descripcion = $"{ObtenerEtiquetaTipo(dato.Tipo)} {dato.Valor}";
            if (!string.IsNullOrWhiteSpace(dato.Etiqueta))
            {
                descripcion += $" ({dato.Etiqueta})";
            }

            partes.Add(descripcion);
        }

        foreach (DTODireccionContactoMensaje direccion in contacto.Direcciones
            .OrderBy(direccion => direccion.Orden))
        {
            string descripcion = string.Join(
                ", ",
                new[] { direccion.Calle, direccion.Ciudad }
                    .Where(valor => !string.IsNullOrWhiteSpace(valor)));
            if (!string.IsNullOrWhiteSpace(descripcion))
            {
                partes.Add(descripcion);
            }
        }

        return partes.Count == 0
            ? null
            : string.Join(SeparadorPartes, partes);
    }

    private static string? ObtenerNombre(DTOContactoMensaje contacto)
    {
        if (!string.IsNullOrWhiteSpace(contacto.NombreFormateado))
        {
            return contacto.NombreFormateado;
        }

        string? nombre = string.Join(
            " ",
            new[] { contacto.Nombres, contacto.Apellidos }
                .Where(valor => !string.IsNullOrWhiteSpace(valor)));

        return string.IsNullOrWhiteSpace(nombre) ? null : nombre;
    }

    private static string ObtenerEtiquetaTipo(string tipo)
    {
        return tipo switch
        {
            TipoDatoContactoConstante.Telefono => "tel",
            TipoDatoContactoConstante.Email => "email",
            TipoDatoContactoConstante.Url => "url",
            _ => tipo
        };
    }
}
