using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;
using PER.Mensajeria.Aplicacion.Contexto.Renderizado;
using PER.Mensajeria.Aplicacion.Contexto.Salida;

namespace PER.Mensajeria.Builder;

public interface IContextoMensajeriaBuilder
{
    IContextoMensajeriaBuilder AgregarFiltro<TFiltro>()
        where TFiltro : class, IFiltroContextoConversacion;

    IContextoMensajeriaBuilder AgregarEstrategiaRenderizado<TEstrategia>()
        where TEstrategia : class, IEstrategiaRenderizadoMensajeContexto;

    IContextoMensajeriaBuilder AgregarEstrategiaLecturaSalida<TEstrategia>()
        where TEstrategia : class, IEstrategiaLecturaMensajeSaliente;

    IContextoMensajeriaBuilder UsarIntencion<TIntencion>()
        where TIntencion : class, IIntencionContextoConversacionServicio;

    IContextoMensajeriaBuilder UsarIntencionOpenRouter(
        string apiKey,
        Action<IOpenRouterMensajeriaBuilder> configurar);

    IContextoMensajeriaBuilder UsarIntencionOpenCode(
        string promptAgente,
        string nombreAgente,
        Action<ConfiguracionIntencionOpenCode> configurar);

    IContextoMensajeriaBuilder UsarCatalogoComandos<TCatalogo>()
        where TCatalogo : class, IProveedorCatalogoComandoContextoServicio;

    IContextoMensajeriaBuilder UsarEjecutorComandos<TEjecutor>()
        where TEjecutor : class, IEjecutorComandoContextoServicio;

    IContextoMensajeriaBuilder UsarEjecutorLineaComando();

}
