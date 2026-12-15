using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Core.Comandos;

namespace PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;

public interface IEstrategiaResultadoComando
{
    Type TipoResultado { get; }

    Resultado<PlanProcesamientoResultadoComando> Procesar(IResultadoComandoContexto resultado);
}
