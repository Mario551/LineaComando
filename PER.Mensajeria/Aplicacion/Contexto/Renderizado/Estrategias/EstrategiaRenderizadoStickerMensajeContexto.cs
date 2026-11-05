using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Un sticker no aporta contenido legible; la IA solo necesita saber que lo es.
/// </summary>
public sealed class EstrategiaRenderizadoStickerMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    public IReadOnlyCollection<string> TiposMensaje { get; } = [TipoMensajeConstante.Sticker];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        return "[Sticker]";
    }
}
