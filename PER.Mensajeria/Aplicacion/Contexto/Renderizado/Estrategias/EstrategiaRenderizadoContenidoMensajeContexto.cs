using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

public sealed class EstrategiaRenderizadoContenidoMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    public IReadOnlyCollection<string> TiposMensaje { get; } =
    [
        TipoMensajeConstante.Texto,
        TipoMensajeConstante.Ubicacion,
        TipoMensajeConstante.NoSoportado
    ];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        return mensaje.Contenido;
    }
}
