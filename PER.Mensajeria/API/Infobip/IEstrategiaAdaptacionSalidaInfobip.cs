using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

public interface IEstrategiaAdaptacionSalidaInfobip
{
    IReadOnlyCollection<string> TiposMensaje { get; }

    DTOResultadoAdaptacionEnvioInfobip Adaptar(DTOEnvioMensajePendiente mensaje);
}
