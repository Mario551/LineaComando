using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.EnvioVentana;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Core.Multimedia;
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

    /// <summary>Plantilla que se envía con la ventana de 24 h cerrada; sin ella el envío queda bloqueado_ventana.</summary>
    IMensajeriaBuilder ConfigurarPlantillaFueraDeVentana(
        ConfiguracionPlantillaFueraDeVentana configuracion);
    IMensajeriaBuilder ConfigurarPreparacionArchivos(
        ConfiguracionPreparacionArchivos configuracion);
    IMensajeriaBuilder ConfigurarMultimediaComando(
        ConfiguracionMultimediaComando configuracion);
    IMensajeriaBuilder ConfigurarMultimediaComando(IConfiguration seccion);
    IMensajeriaBuilder AgregarProveedorUrlMultimedia<T>(
        string nombre,
        bool predeterminado = false)
        where T : class, IProveedorUrlMultimedia;
    IMensajeriaBuilder AgregarProveedorUrlMultimedia(
        string nombre,
        Func<IServiceProvider, IProveedorUrlMultimedia> factoria,
        bool predeterminado = false);
    IMensajeriaBuilder AgregarEstrategiaResultadoComando<TImplementacion>()
        where TImplementacion : class, IEstrategiaResultadoComando;
    IMensajeriaBuilder AgregarAlmacenamientoArchivos<TAlmacenamiento>()
        where TAlmacenamiento : class, IAlmacenamientoArchivosMensajeria;
    IMensajeriaBuilder AgregarAlmacenamientoArchivosDisco(string rutaBase);
    IMensajeriaBuilder AgregarWorkerMensajeria<TComunicacion>()
        where TComunicacion : class, IComunicacionMensajeriaAPI;
    IMensajeriaBuilder AgregarWorkerMensajeriaEntradaInfobip();
    IMensajeriaBuilder AgregarWorkerMensajeriaInfobip(
        Uri servidor,
        string apiKey,
        Action<ConfiguracionClienteInfobip>? configurar = null);
}
