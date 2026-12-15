using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Core.Comandos;

namespace PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;

public sealed class EstrategiaResultadoTextoComando : IEstrategiaResultadoComando
{
    public Type TipoResultado => typeof(ResultadoTextoComando);

    public Resultado<PlanProcesamientoResultadoComando> Procesar(IResultadoComandoContexto resultado)
    {
        return Resultado<PlanProcesamientoResultadoComando>.Fallo("stub rojo");
    }
}
