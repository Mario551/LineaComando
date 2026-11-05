namespace PER.Mensajeria.Aplicacion.Contexto.Multimedia;

/// <summary>
/// Valida los mensajes <c>multimedia</c> de una respuesta contra el contexto de la
/// linea actual y los transforma en mensajes salientes con una referencia de
/// archivo. La obtencion de la URL al enviar no forma parte de esta pieza.
/// </summary>
public interface IValidadorSalidasContexto
{
    /// <summary>
    /// Valida los mensajes y devuelve, si todo es correcto, la lista con los
    /// mensajes multimedia transformados en mensajes normales. Los mensajes de
    /// otros tipos y su orden se conservan.
    /// </summary>
    /// <param name="mensajes">Mensajes de la respuesta de la IA.</param>
    /// <param name="entradasContexto">Entradas de contexto de la linea actual.</param>
    ResultadoValidacionSalidasContexto Validar(
        IReadOnlyList<MensajeSalienteContexto> mensajes,
        IReadOnlyList<MetadataEntradaContextoIA> entradasContexto);
}
