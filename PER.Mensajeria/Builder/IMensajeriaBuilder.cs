using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Servicio.Orquestador;
using Microsoft.Extensions.Configuration;

namespace PER.Mensajeria.Builder;

public interface IMensajeriaBuilder
{
    IMensajeriaBuilder UsarPostgreSQL(string cadenaConexion);
    IMensajeriaBuilder UsarPostgreSQL(string cadenaConexion, string? esquema);
    IMensajeriaBuilder UsarSqlServer(string cadenaConexion);
    IMensajeriaBuilder UsarSqlServer(string cadenaConexion, string? esquema);
    IMensajeriaBuilder ConfigurarLineaConversacion(TimeSpan tiempoMaximoInactividad);
    IMensajeriaBuilder ConfigurarContexto(Action<IContextoMensajeriaBuilder> configurarContexto);
    IMensajeriaBuilder ConfigurarContextoConversacion(ConfiguracionContextoConversacion configuracion);
    IMensajeriaBuilder ConfigurarOrquestadorContexto(ConfiguracionOrquestadorContexto configuracion);
    IMensajeriaBuilder ConfigurarAgrupacionMensajesEntrada(
        ConfiguracionAgrupacionMensajesEntrada configuracion);
    IMensajeriaBuilder ConfigurarTiposMensajeEntrada(IConfiguration seccion);
    IMensajeriaBuilder ConfigurarTiposMensajeEntrada(
        ConfiguracionTiposMensajeEntrada configuracion);
    IMensajeriaBuilder ConfigurarTiposMensajeSalida(IConfiguration seccion);
    IMensajeriaBuilder ConfigurarTiposMensajeSalida(
        ConfiguracionTiposMensajeSalida configuracion);
    IMensajeriaBuilder AgregarWorkerOrquestador();
    IMensajeriaBuilder AgregarPasarelaNotificacionAdministrador<TPasarela>()
        where TPasarela : class, IPasarelaNotificacionAdministrador;
    IMensajeriaBuilder ConfigurarNotificacionAdministrador(
        ConfiguracionNotificacionAdministrador configuracion);
    IMensajeriaBuilder AgregarWorkerMensajeria<TComunicacion>()
        where TComunicacion : class, IComunicacionMensajeriaAPI;
    IMensajeriaBuilder AgregarWorkerMensajeriaEntradaInfobip();
    IMensajeriaBuilder AgregarWorkerMensajeriaInfobip(
        Uri servidor,
        string apiKey,
        Action<ConfiguracionClienteInfobip>? configurar = null);
}
