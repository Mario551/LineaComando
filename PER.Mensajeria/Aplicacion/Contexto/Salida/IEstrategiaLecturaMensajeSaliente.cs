using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

/// <summary>
/// Lee un elemento de <c>mensajes[]</c> segun el protocolo de un tipo de
/// mensaje saliente concreto.
/// </summary>
public interface IEstrategiaLecturaMensajeSaliente
{
    /// <summary>
    /// Tipo de mensaje que atiende la estrategia.
    /// </summary>
    string TipoMensaje { get; }

    /// <summary>
    /// Forma JSON del tipo y sus limites, en texto listo para el prompt de la IA.
    /// </summary>
    string DescripcionProtocolo { get; }

    /// <summary>
    /// Convierte un elemento de <c>mensajes[]</c> en un mensaje saliente o en una
    /// lista de errores legibles para la IA.
    /// </summary>
    ResultadoLecturaMensajeSaliente Leer(JsonElement mensaje);
}
