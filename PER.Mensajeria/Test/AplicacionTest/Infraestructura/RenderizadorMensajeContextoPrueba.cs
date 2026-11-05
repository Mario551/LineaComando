using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.Renderizado;
using PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

namespace AplicacionTest.Infraestructura;

public static class RenderizadorMensajeContextoPrueba
{
    public static RenderizadorMensajeContexto Crear(ICapacidadesModeloIA? capacidades = null)
    {
        return new RenderizadorMensajeContexto(
        [
            new EstrategiaRenderizadoContenidoMensajeContexto(),
            new EstrategiaRenderizadoMediosMensajeContexto(
                capacidades ?? new CapacidadesModeloIA
                {
                    Imagen = true,
                    Audio = true,
                    Video = true,
                    Documento = true
                }),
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
