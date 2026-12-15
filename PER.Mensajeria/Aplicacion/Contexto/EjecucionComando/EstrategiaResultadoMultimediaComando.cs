using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Core.Multimedia;

namespace PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;

public sealed class EstrategiaResultadoMultimediaComando : IEstrategiaResultadoComando
{
    public EstrategiaResultadoMultimediaComando(
        ConfiguracionMultimediaComando? configuracion = null,
        IRegistroProveedoresUrlMultimedia? registroProveedores = null)
    {
    }

    public Type TipoResultado => typeof(ResultadoMultimediaComando);

    public Resultado<PlanProcesamientoResultadoComando> Procesar(IResultadoComandoContexto resultado)
    {
        return Resultado<PlanProcesamientoResultadoComando>.Fallo("stub rojo");
    }
}
