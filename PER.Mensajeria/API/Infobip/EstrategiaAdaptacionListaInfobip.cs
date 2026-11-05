using System.Globalization;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

/// <summary>
/// Mensajes interactivos con una lista de opciones agrupadas en secciones.
/// </summary>
public sealed class EstrategiaAdaptacionListaInfobip :
    IEstrategiaAdaptacionSalidaInfobip
{
    public IReadOnlyCollection<string> TiposMensaje { get; } = ["lista"];

    public DTOResultadoAdaptacionEnvioInfobip Adaptar(DTOEnvioMensajePendiente mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        if (string.IsNullOrWhiteSpace(mensaje.Mensaje.Contenido))
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "El mensaje de lista no contiene texto para enviar.");
        }

        string? textoBoton = mensaje.Mensaje.Interactivo?.TextoBoton;
        if (string.IsNullOrWhiteSpace(textoBoton))
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "El mensaje de lista no contiene el texto del botón.");
        }

        if (mensaje.Mensaje.Opciones.Count == 0)
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "El mensaje de lista no contiene opciones para enviar.");
        }

        DTOInfobipEnvioListaSolicitud cuerpo = new()
        {
            From = mensaje.Cuenta,
            To = mensaje.IdentificadorDestinatario,
            CallbackData = mensaje.IDEnvioMensaje.ToString(CultureInfo.InvariantCulture),
            Content = new DTOInfobipContenidoLista
            {
                Body = new DTOInfobipContenidoTexto { Text = mensaje.Mensaje.Contenido },
                Action = new DTOInfobipAccionLista
                {
                    Title = textoBoton,
                    Sections = AgruparSecciones(mensaje.Mensaje.Opciones)
                },
                Header = InteractivoInfobipSalida.Encabezado(
                    mensaje.Mensaje.Interactivo?.Encabezado),
                Footer = InteractivoInfobipSalida.Pie(mensaje.Mensaje.Interactivo?.Pie)
            }
        };

        return ResultadoAdaptacionInfobip.Exito("/whatsapp/1/message/interactive/list", cuerpo);
    }

    private static List<DTOInfobipSeccionLista> AgruparSecciones(
        IEnumerable<DTOOpcionMensajeSaliente> opciones)
    {
        List<DTOInfobipSeccionLista> secciones = [];
        Dictionary<string, DTOInfobipSeccionLista> porNombre = new(StringComparer.Ordinal);

        foreach (DTOOpcionMensajeSaliente opcion in opciones.OrderBy(opcion => opcion.Orden))
        {
            string? titulo = string.IsNullOrWhiteSpace(opcion.Seccion) ? null : opcion.Seccion;
            string clave = titulo ?? string.Empty;

            if (!porNombre.TryGetValue(clave, out DTOInfobipSeccionLista? seccion))
            {
                seccion = new DTOInfobipSeccionLista { Title = titulo };
                porNombre[clave] = seccion;
                secciones.Add(seccion);
            }

            seccion.Rows.Add(new DTOInfobipFilaLista
            {
                Id = opcion.Identificador,
                Title = opcion.Titulo,
                Description = string.IsNullOrWhiteSpace(opcion.Descripcion)
                    ? null
                    : opcion.Descripcion
            });
        }

        return secciones;
    }
}
