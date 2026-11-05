using System.Globalization;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

/// <summary>
/// Mensajes interactivos con hasta tres botones de respuesta rapida.
/// </summary>
public sealed class EstrategiaAdaptacionBotonesInfobip :
    IEstrategiaAdaptacionSalidaInfobip
{
    private const int MinimoBotones = 1;
    private const int MaximoBotones = 3;

    public IReadOnlyCollection<string> TiposMensaje { get; } = ["botones"];

    public DTOResultadoAdaptacionEnvioInfobip Adaptar(DTOEnvioMensajePendiente mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        if (string.IsNullOrWhiteSpace(mensaje.Mensaje.Contenido))
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "El mensaje de botones no contiene texto para enviar.");
        }

        if (mensaje.Mensaje.Opciones.Count < MinimoBotones
            || mensaje.Mensaje.Opciones.Count > MaximoBotones)
        {
            return ResultadoAdaptacionInfobip.Fallo(
                $"El mensaje de botones requiere entre {MinimoBotones} y {MaximoBotones} "
                + $"opciones; se recibieron {mensaje.Mensaje.Opciones.Count}.");
        }

        List<DTOInfobipBotonInteractivo> botones = mensaje.Mensaje.Opciones
            .OrderBy(opcion => opcion.Orden)
            .Select(opcion => new DTOInfobipBotonInteractivo
            {
                Id = opcion.Identificador,
                Title = opcion.Titulo
            })
            .ToList();

        DTOInfobipEnvioBotonesSolicitud cuerpo = new()
        {
            From = mensaje.Cuenta,
            To = mensaje.IdentificadorDestinatario,
            CallbackData = mensaje.IDEnvioMensaje.ToString(CultureInfo.InvariantCulture),
            Content = new DTOInfobipContenidoBotones
            {
                Body = new DTOInfobipContenidoTexto { Text = mensaje.Mensaje.Contenido },
                Action = new DTOInfobipAccionBotones { Buttons = botones },
                Header = InteractivoInfobipSalida.Encabezado(
                    mensaje.Mensaje.Interactivo?.Encabezado),
                Footer = InteractivoInfobipSalida.Pie(mensaje.Mensaje.Interactivo?.Pie)
            }
        };

        return ResultadoAdaptacionInfobip.Exito(
            "/whatsapp/1/message/interactive/buttons",
            cuerpo);
    }
}
