namespace PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;

public sealed class PlanProcesamientoResultadoComando
{
    public string ContenidoParaIA { get; init; } = string.Empty;
    public IReadOnlyList<ElementoMultimediaContexto> ElementosMultimedia { get; init; } = [];
}
