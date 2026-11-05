namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado;

/// <summary>
/// Convierte un mensaje entrante en el texto que recibe la IA para un tipo de
/// mensaje concreto.
/// </summary>
public interface IEstrategiaRenderizadoMensajeContexto
{
    /// <summary>
    /// Tipos genericos de mensaje que atiende la estrategia.
    /// </summary>
    IReadOnlyCollection<string> TiposMensaje { get; }

    /// <summary>
    /// Indica si el texto de la estrategia ya incluye la cita del mensaje
    /// referido, en cuyo caso el renderizador no antepone el prefijo generico.
    /// </summary>
    bool IncluyeCitaPropia => false;

    string? Renderizar(MensajeEntranteContexto mensaje);
}
