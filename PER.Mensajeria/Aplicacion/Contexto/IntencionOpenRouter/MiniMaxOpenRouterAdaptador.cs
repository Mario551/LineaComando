using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.Contexto.Salida;

namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;

/// <summary>
/// Adaptador del modelo MiniMax M3. Toda la logica vive en
/// <see cref="OpenRouterModeloAdaptador"/>; esta clase solo fija la configuracion
/// y el nombre del adaptador que se publica en la informacion tecnica.
/// </summary>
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
