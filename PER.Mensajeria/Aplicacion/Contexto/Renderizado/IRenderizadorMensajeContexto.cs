namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado;

/// <summary>
/// Obtiene el texto con el que se representa un mensaje entrante en el contexto
/// de la IA.
/// </summary>
public interface IRenderizadorMensajeContexto
{
    string? Renderizar(MensajeEntranteContexto mensaje);
}
