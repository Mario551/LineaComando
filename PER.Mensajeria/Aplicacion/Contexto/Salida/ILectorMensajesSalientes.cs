using System.Text.Json;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

/// <summary>
/// Lee la respuesta terminal de la IA (<c>{"accion":"responder","mensajes":[...]}</c>)
/// despachando cada elemento a la estrategia de su tipo.
/// </summary>
public interface ILectorMensajesSalientes
{
    /// <summary>
    /// Tipos que hoy puede emitir la IA: las estrategias registradas menos los
    /// tipos desactivados por configuracion. <c>texto</c> siempre esta.
    /// </summary>
    IReadOnlyCollection<string> TiposDisponibles { get; }

    /// <summary>
    /// Descripciones de protocolo de los tipos disponibles, en el orden en que
    /// se registraron las estrategias.
    /// </summary>
    IReadOnlyCollection<string> DescripcionesProtocolo { get; }

    ResultadoLecturaMensajesSalientes Leer(JsonElement raiz);
}
