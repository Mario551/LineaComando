using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

public class AdaptadorMensajeSalidaInfobip : IAdaptadorMensajeSalidaInfobip
{
    private const string CanalWhatsApp = "whatsapp";
    private const string TipoDestinatarioTelefono = "telefono";

    private readonly IReadOnlyDictionary<string, IEstrategiaAdaptacionSalidaInfobip> estrategias;

    public AdaptadorMensajeSalidaInfobip(
        IEnumerable<IEstrategiaAdaptacionSalidaInfobip> estrategias)
    {
        ArgumentNullException.ThrowIfNull(estrategias);

        Dictionary<string, IEstrategiaAdaptacionSalidaInfobip> indice =
            new(StringComparer.Ordinal);

        foreach (IEstrategiaAdaptacionSalidaInfobip estrategia in estrategias)
        {
            ArgumentNullException.ThrowIfNull(estrategia);

            foreach (string tipo in estrategia.TiposMensaje)
            {
                if (indice.TryGetValue(tipo, out IEstrategiaAdaptacionSalidaInfobip? existente))
                {
                    throw new InvalidOperationException(
                        $"El tipo de mensaje '{tipo}' lo declaran las estrategias "
                        + $"'{existente.GetType().Name}' y '{estrategia.GetType().Name}'.");
                }

                indice[tipo] = estrategia;
            }
        }

        this.estrategias = indice;
    }

    public DTOResultadoAdaptacionEnvioInfobip Adaptar(
        DTOEnvioMensajePendiente mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        string? errorComun = ValidarDatosComunes(mensaje);
        if (errorComun is not null)
        {
            return ResultadoAdaptacionInfobip.Fallo(errorComun);
        }

        // Cuando el envío lleva plantilla, se usa siempre la estrategia de
        // plantillas aunque el tipo original sea texto, botones, etc. El mensaje
        // original sigue registrado y solo cambia la solicitud al canal.
        string tipoMensaje = mensaje.Plantilla is not null
            ? EstrategiaAdaptacionPlantillaInfobip.TipoMensaje
            : mensaje.Mensaje.TipoMensaje;

        if (!estrategias.TryGetValue(
                tipoMensaje,
                out IEstrategiaAdaptacionSalidaInfobip? estrategia))
        {
            return ResultadoAdaptacionInfobip.Fallo(
                $"El tipo de mensaje '{tipoMensaje}' no está soportado "
                + "por el adaptador Infobip.");
        }

        return estrategia.Adaptar(mensaje);
    }

    private static string? ValidarDatosComunes(DTOEnvioMensajePendiente mensaje)
    {
        if (mensaje.IDEnvioMensaje <= 0)
        {
            return "El identificador del envío debe ser mayor que cero.";
        }

        if (!string.Equals(mensaje.Canal, CanalWhatsApp, StringComparison.OrdinalIgnoreCase))
        {
            return $"El canal '{mensaje.Canal}' no está soportado por Infobip WhatsApp.";
        }

        if (string.IsNullOrWhiteSpace(mensaje.Cuenta))
        {
            return "La cuenta emisora de Infobip es obligatoria.";
        }

        if (!string.Equals(
                mensaje.TipoDestinatario,
                TipoDestinatarioTelefono,
                StringComparison.OrdinalIgnoreCase))
        {
            return $"El tipo de destinatario '{mensaje.TipoDestinatario}' no está soportado por Infobip.";
        }

        if (string.IsNullOrWhiteSpace(mensaje.IdentificadorDestinatario))
        {
            return "El identificador del destinatario es obligatorio.";
        }

        return null;
    }
}
