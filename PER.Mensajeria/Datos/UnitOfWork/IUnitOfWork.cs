using PER.Mensajeria.Datos.Repositorio.ArchivoMensaje;
using PER.Mensajeria.Datos.Repositorio.AutenticacionMensaje;
using PER.Mensajeria.Datos.Repositorio.CampoFormularioMensaje;
using PER.Mensajeria.Datos.Repositorio.CanalComunicacion;
using PER.Mensajeria.Datos.Repositorio.ConfirmacionPagoMensaje;
using PER.Mensajeria.Datos.Repositorio.Contacto;
using PER.Mensajeria.Datos.Repositorio.Conversacion;
using PER.Mensajeria.Datos.Repositorio.ConversacionParticipante;
using PER.Mensajeria.Datos.Repositorio.CuentaCanal;
using PER.Mensajeria.Datos.Repositorio.DatoContacto;
using PER.Mensajeria.Datos.Repositorio.DireccionContacto;
using PER.Mensajeria.Datos.Repositorio.EnvioMensaje;
using PER.Mensajeria.Datos.Repositorio.Infobip;
using PER.Mensajeria.Datos.Repositorio.LineaConversacion;
using PER.Mensajeria.Datos.Repositorio.Mensaje;
using PER.Mensajeria.Datos.Repositorio.MensajeInteractivo;
using PER.Mensajeria.Datos.Repositorio.NotificacionAdministrador;
using PER.Mensajeria.Datos.Repositorio.OpcionMensaje;
using PER.Mensajeria.Datos.Repositorio.ParticipanteConversacion;
using PER.Mensajeria.Datos.Repositorio.PedidoMensaje;
using PER.Mensajeria.Datos.Repositorio.PermisoLlamadaMensaje;
using PER.Mensajeria.Datos.Repositorio.ProcesamientoInternoMensaje;
using PER.Mensajeria.Datos.Repositorio.ProductoPedidoMensaje;
using PER.Mensajeria.Datos.Repositorio.RespuestaInteractivaMensaje;
using PER.Mensajeria.Datos.Repositorio.TipoContenidoArchivo;
using PER.Mensajeria.Datos.Repositorio;

namespace PER.Mensajeria.Datos.UnitOfWork;

public interface IUnitOfWork
{
    IMensajeRepositorio MensajeRepositorio { get; }
    IConversacionRepositorio ConversacionRepositorio { get; }
    IProcesamientoInternoMensajeRepositorio ProcesamientoInternoMensajeRepositorio { get; }
    IEnvioMensajeRepositorio EnvioMensajeRepositorio { get; }
    ICanalComunicacionRepositorio CanalComunicacionRepositorio => throw new NotImplementedException();
    ICuentaCanalRepositorio CuentaCanalRepositorio => throw new NotImplementedException();
    IParticipanteConversacionRepositorio ParticipanteConversacionRepositorio => throw new NotImplementedException();
    IConversacionParticipanteRepositorio ConversacionParticipanteRepositorio => throw new NotImplementedException();
    ILineaConversacionRepositorio LineaConversacionRepositorio => throw new NotImplementedException();
    IArchivoMensajeRepositorio ArchivoMensajeRepositorio => throw new NotImplementedException();
    ITipoContenidoArchivoRepositorio TipoContenidoArchivoRepositorio => throw new NotImplementedException();
    IMetadataEntradaContextoIARepositorio MetadataEntradaContextoIARepositorio => throw new NotImplementedException();
    IInformacionTecnicaLlamadaIALineaConversacionRepositorio InformacionTecnicaLlamadaIALineaConversacionRepositorio => throw new NotImplementedException();
    ICompactacionContextoConversacionRepositorio CompactacionContextoConversacionRepositorio => throw new NotImplementedException();
    IEjecucionComandoContextoRepositorio EjecucionComandoContextoRepositorio => throw new NotImplementedException();
    IWebhookReceiptInfobipRepositorio WebhookReceiptInfobipRepositorio => throw new NotImplementedException();
    IProcesamientoMensajeEntranteInfobipRepositorio ProcesamientoMensajeEntranteInfobipRepositorio => throw new NotImplementedException();
    IIntentoEnvioMensajeInfobipRepositorio IntentoEnvioMensajeInfobipRepositorio => throw new NotImplementedException();
    IInformeEntregaInfobipRepositorio InformeEntregaInfobipRepositorio => throw new NotImplementedException();
    INotificacionAdministradorRepositorio NotificacionAdministradorRepositorio => throw new NotImplementedException();
    IContactoRepositorio ContactoRepositorio => throw new NotImplementedException();
    IDatoContactoRepositorio DatoContactoRepositorio => throw new NotImplementedException();
    IDireccionContactoRepositorio DireccionContactoRepositorio => throw new NotImplementedException();
    IRespuestaInteractivaMensajeRepositorio RespuestaInteractivaMensajeRepositorio => throw new NotImplementedException();
    ICampoFormularioMensajeRepositorio CampoFormularioMensajeRepositorio => throw new NotImplementedException();
    IPedidoMensajeRepositorio PedidoMensajeRepositorio => throw new NotImplementedException();
    IProductoPedidoMensajeRepositorio ProductoPedidoMensajeRepositorio => throw new NotImplementedException();
    IConfirmacionPagoMensajeRepositorio ConfirmacionPagoMensajeRepositorio => throw new NotImplementedException();
    IPermisoLlamadaMensajeRepositorio PermisoLlamadaMensajeRepositorio => throw new NotImplementedException();
    IAutenticacionMensajeRepositorio AutenticacionMensajeRepositorio => throw new NotImplementedException();
    IMensajeInteractivoRepositorio MensajeInteractivoRepositorio => throw new NotImplementedException();
    IOpcionMensajeRepositorio OpcionMensajeRepositorio => throw new NotImplementedException();

    Task<int> SaveChangesAsync();
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
    Task BeginTransactionAsync(CancellationToken cancellationToken);
    Task CommitTransactionAsync(CancellationToken cancellationToken);
    Task RollbackTransactionAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Crea un punto de guardado dentro de la transaccion activa. Los
    /// repositorios sin transaccion pueden ignorarlo.
    /// </summary>
    Task CrearPuntoGuardadoAsync(string nombre, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    /// <summary>Revierte los cambios posteriores al punto de guardado indicado.</summary>
    Task RevertirAPuntoGuardadoAsync(string nombre, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    /// <summary>Libera el punto de guardado indicado.</summary>
    Task LiberarPuntoGuardadoAsync(string nombre, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
