using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

public sealed class EstrategiaRenderizadoStickerMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    public IReadOnlyCollection<string> TiposMensaje { get; } = [TipoMensajeConstante.Sticker];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        return "[Sticker]";
    }
}
