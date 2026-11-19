using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.Contexto.Salida;

namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;

public class MiniMaxOpenRouterAdaptador : OpenRouterModeloAdaptador
{
    public MiniMaxOpenRouterAdaptador(
        ConfiguracionMiniMaxOpenRouter configuracion,
        ILectorMensajesSalientes lectorMensajesSalientes,
        ILogger<MiniMaxOpenRouterAdaptador>? logger = null,
        IEnumerable<IAlmacenamientoArchivosMensajeria>? almacenamientos = null)
        : base(configuracion, lectorMensajesSalientes, logger, almacenamientos)
    {
    }
}
