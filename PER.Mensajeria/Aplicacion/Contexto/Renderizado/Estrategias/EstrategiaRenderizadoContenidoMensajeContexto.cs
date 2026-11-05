using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Tipos cuyo texto para la IA sigue siendo el contenido del mensaje.
/// </summary>
public sealed class EstrategiaRenderizadoContenidoMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    public IReadOnlyCollection<string> TiposMensaje { get; } =
    [
        TipoMensajeConstante.Texto,
        TipoMensajeConstante.Ubicacion,
        TipoMensajeConstante.Imagen,
        TipoMensajeConstante.Video,
        TipoMensajeConstante.Audio,
        TipoMensajeConstante.Documento,
        TipoMensajeConstante.NoSoportado
    ];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        return mensaje.Contenido;
    }
}
