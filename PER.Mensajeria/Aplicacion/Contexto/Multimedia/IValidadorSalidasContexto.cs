namespace PER.Mensajeria.Aplicacion.Contexto.Multimedia;

public interface IValidadorSalidasContexto
{
    /// <summary>Conserva los mensajes de otros tipos y su orden.</summary>
    ResultadoValidacionSalidasContexto Validar(
        IReadOnlyList<MensajeSalienteContexto> mensajes,
        IReadOnlyList<MetadataEntradaContextoIA> entradasContexto);
}
