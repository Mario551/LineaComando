using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Core.Comandos;

namespace PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;

public class ResultadoEjecucionComandoContexto
{
    public Resultado<IResultadoComandoContexto> Resultado { get; set; } = Resultado<IResultadoComandoContexto>.Fallo("La ejecucion no tiene resultado.");
    public MetadataEntradaContextoIA? MetadataEntradaResultado { get; set; }
}
