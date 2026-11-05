using System.Globalization;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

/// <summary>
/// Mensaje de plantilla aprobada por Meta, usado cuando la ventana de 24 h de
/// WhatsApp esta cerrada.
/// </summary>
public sealed class EstrategiaAdaptacionPlantillaInfobip :
    IEstrategiaAdaptacionSalidaInfobip
{
    /// <summary>Endpoint de Infobip para enviar plantillas de WhatsApp.</summary>
    public const string Endpoint = "/whatsapp/1/message/template";

    /// <summary>Tipo interno que identifica un envio de plantilla.</summary>
    public const string TipoMensaje = "plantilla";

    public IReadOnlyCollection<string> TiposMensaje { get; } = [TipoMensaje];

    public DTOResultadoAdaptacionEnvioInfobip Adaptar(DTOEnvioMensajePendiente mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        DTOPlantillaMensajeSaliente? plantilla = mensaje.Plantilla;

        if (plantilla is null
            || string.IsNullOrWhiteSpace(plantilla.NombrePlantilla)
            || string.IsNullOrWhiteSpace(plantilla.Idioma))
        {
            return ResultadoAdaptacionInfobip.Fallo(
                "El mensaje fuera de la ventana no contiene una plantilla válida.");
        }

        DTOInfobipEnvioPlantillaSolicitud cuerpo = new()
        {
            Messages =
            [
                new DTOInfobipMensajePlantillaSolicitud
                {
                    From = mensaje.Cuenta,
                    To = mensaje.IdentificadorDestinatario,
                    CallbackData = mensaje.IDEnvioMensaje.ToString(
                        CultureInfo.InvariantCulture),
                    Content = new DTOInfobipContenidoPlantilla
                    {
                        TemplateName = plantilla.NombrePlantilla,
                        Language = plantilla.Idioma,
                        TemplateData = new DTOInfobipDatosPlantilla
                        {
                            Body = new DTOInfobipCuerpoPlantilla
                            {
                                Placeholders = (plantilla.Marcadores ?? []).ToList()
                            }
                        }
                    }
                }
            ]
        };

        return ResultadoAdaptacionInfobip.Exito(Endpoint, cuerpo);
    }
}
