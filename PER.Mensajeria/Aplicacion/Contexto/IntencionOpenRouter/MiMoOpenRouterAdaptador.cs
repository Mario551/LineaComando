using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.Contexto.Salida;

namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;

public class MiMoOpenRouterAdaptador : OpenRouterModeloAdaptador
{
    public MiMoOpenRouterAdaptador(
        ConfiguracionMiMoOpenRouter configuracion,
        ILectorMensajesSalientes lectorMensajesSalientes,
        ILogger<MiMoOpenRouterAdaptador>? logger = null,
        IEnumerable<IAlmacenamientoArchivosMensajeria>? almacenamientos = null)
        : base(configuracion, lectorMensajesSalientes, logger, almacenamientos)
    {
    }
}
