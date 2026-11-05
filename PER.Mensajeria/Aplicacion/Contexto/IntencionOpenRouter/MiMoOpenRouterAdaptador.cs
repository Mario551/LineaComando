using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.Contexto.Salida;

namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;

/// <summary>
/// Adaptador del modelo Xiaomi MiMo V2.6 Flash. Toda la logica vive en
/// <see cref="OpenRouterModeloAdaptador"/>; esta clase solo fija la configuracion
/// y el nombre del adaptador que se publica en la informacion tecnica.
/// </summary>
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
