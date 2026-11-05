using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

/// <summary>
/// Convierte un mensaje saliente pendiente en la solicitud HTTP de Infobip para
/// uno o varios tipos de mensaje. El adaptador valida los datos comunes y elige
/// la estrategia segun <see cref="DTOMensajeSaliente.TipoMensaje"/>.
/// </summary>
public interface IEstrategiaAdaptacionSalidaInfobip
{
    /// <summary>
    /// Tipos de mensaje que atiende la estrategia.
    /// </summary>
    IReadOnlyCollection<string> TiposMensaje { get; }

    /// <summary>
    /// Construye la solicitud de Infobip para el mensaje indicado.
    /// </summary>
    DTOResultadoAdaptacionEnvioInfobip Adaptar(DTOEnvioMensajePendiente mensaje);
}
