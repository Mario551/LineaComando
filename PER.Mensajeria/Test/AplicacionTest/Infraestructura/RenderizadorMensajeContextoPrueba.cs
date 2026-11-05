using PER.Mensajeria.Aplicacion.Contexto.Renderizado;
using PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

namespace AplicacionTest.Infraestructura;

public static class RenderizadorMensajeContextoPrueba
{
    public static RenderizadorMensajeContexto Crear()
    {
        return new RenderizadorMensajeContexto(
        [
            new EstrategiaRenderizadoContenidoMensajeContexto(),
            new EstrategiaRenderizadoStickerMensajeContexto(),
            new EstrategiaRenderizadoContactoMensajeContexto(),
            new EstrategiaRenderizadoReaccionMensajeContexto(),
            new EstrategiaRenderizadoRespuestaInteractivaMensajeContexto(),
            new EstrategiaRenderizadoFormularioMensajeContexto(),
            new EstrategiaRenderizadoPedidoMensajeContexto(),
            new EstrategiaRenderizadoConfirmacionPagoMensajeContexto(),
            new EstrategiaRenderizadoPermisoLlamadaMensajeContexto(),
            new EstrategiaRenderizadoAutenticacionMensajeContexto()
        ]);
    }
}
