using PER.Mensajeria.Datos.Contexto;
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
using PER.Mensajeria.Datos.Repositorio.ElementoMultimediaContexto;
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
using Microsoft.EntityFrameworkCore.Storage;

namespace PER.Mensajeria.Datos.UnitOfWork;

public class UnitOfWork : IUnitOfWork
{
    private readonly MensajeriaContextoDB contexto;
    private IDbContextTransaction? transaccion;
    private IMensajeRepositorio? mensajeRepositorio;
    private IConversacionRepositorio? conversacionRepositorio;
    private IProcesamientoInternoMensajeRepositorio? procesamientoInternoMensajeRepositorio;
    private IEnvioMensajeRepositorio? envioMensajeRepositorio;
    private ICanalComunicacionRepositorio? canalComunicacionRepositorio;
    private ICuentaCanalRepositorio? cuentaCanalRepositorio;
    private IParticipanteConversacionRepositorio? participanteConversacionRepositorio;
    private IConversacionParticipanteRepositorio? conversacionParticipanteRepositorio;
    private ILineaConversacionRepositorio? lineaConversacionRepositorio;
    private IArchivoMensajeRepositorio? archivoMensajeRepositorio;
    private ITipoContenidoArchivoRepositorio? tipoContenidoArchivoRepositorio;
    private IMetadataEntradaContextoIARepositorio? metadataEntradaContextoIARepositorio;
    private IInformacionTecnicaLlamadaIALineaConversacionRepositorio? informacionTecnicaLlamadaIALineaConversacionRepositorio;
    private ICompactacionContextoConversacionRepositorio? compactacionContextoConversacionRepositorio;
    private IEjecucionComandoContextoRepositorio? ejecucionComandoContextoRepositorio;
    private IWebhookReceiptInfobipRepositorio? webhookReceiptInfobipRepositorio;
    private IProcesamientoMensajeEntranteInfobipRepositorio? procesamientoMensajeEntranteInfobipRepositorio;
    private IIntentoEnvioMensajeInfobipRepositorio? intentoEnvioMensajeInfobipRepositorio;
    private IInformeEntregaInfobipRepositorio? informeEntregaInfobipRepositorio;
    private INotificacionAdministradorRepositorio? notificacionAdministradorRepositorio;
    private IContactoRepositorio? contactoRepositorio;
    private IDatoContactoRepositorio? datoContactoRepositorio;
    private IDireccionContactoRepositorio? direccionContactoRepositorio;
    private IRespuestaInteractivaMensajeRepositorio? respuestaInteractivaMensajeRepositorio;
    private ICampoFormularioMensajeRepositorio? campoFormularioMensajeRepositorio;
    private IPedidoMensajeRepositorio? pedidoMensajeRepositorio;
    private IProductoPedidoMensajeRepositorio? productoPedidoMensajeRepositorio;
    private IConfirmacionPagoMensajeRepositorio? confirmacionPagoMensajeRepositorio;
    private IPermisoLlamadaMensajeRepositorio? permisoLlamadaMensajeRepositorio;
    private IAutenticacionMensajeRepositorio? autenticacionMensajeRepositorio;
    private IMensajeInteractivoRepositorio? mensajeInteractivoRepositorio;
    private IOpcionMensajeRepositorio? opcionMensajeRepositorio;
    private IElementoMultimediaContextoRepositorio? elementoMultimediaContextoRepositorio;

    public UnitOfWork(MensajeriaContextoDB contexto)
    {
        this.contexto = contexto;
    }

    public IMensajeRepositorio MensajeRepositorio
    {
        get
        {
            return mensajeRepositorio ??= new MensajeRepositorio(contexto);
        }
    }

    public IConversacionRepositorio ConversacionRepositorio
    {
        get
        {
            return conversacionRepositorio ??= new ConversacionRepositorio(contexto);
        }
    }

    public IProcesamientoInternoMensajeRepositorio ProcesamientoInternoMensajeRepositorio
    {
        get
        {
            return procesamientoInternoMensajeRepositorio ??= new ProcesamientoInternoMensajeRepositorio(contexto);
        }
    }

    public IEnvioMensajeRepositorio EnvioMensajeRepositorio
    {
        get
        {
            return envioMensajeRepositorio ??= new EnvioMensajeRepositorio(contexto);
        }
    }

    public ICanalComunicacionRepositorio CanalComunicacionRepositorio
    {
        get
        {
            return canalComunicacionRepositorio ??= new CanalComunicacionRepositorio(contexto);
        }
    }

    public ICuentaCanalRepositorio CuentaCanalRepositorio
    {
        get
        {
            return cuentaCanalRepositorio ??= new CuentaCanalRepositorio(contexto);
        }
    }

    public IParticipanteConversacionRepositorio ParticipanteConversacionRepositorio
    {
        get
        {
            return participanteConversacionRepositorio ??= new ParticipanteConversacionRepositorio(contexto);
        }
    }

    public IConversacionParticipanteRepositorio ConversacionParticipanteRepositorio
    {
        get
        {
            return conversacionParticipanteRepositorio ??= new ConversacionParticipanteRepositorio(contexto);
        }
    }

    public ILineaConversacionRepositorio LineaConversacionRepositorio
    {
        get
        {
            return lineaConversacionRepositorio ??= new LineaConversacionRepositorio(contexto);
        }
    }

    public IArchivoMensajeRepositorio ArchivoMensajeRepositorio
    {
        get
        {
            return archivoMensajeRepositorio ??= new ArchivoMensajeRepositorio(contexto);
        }
    }

    public ITipoContenidoArchivoRepositorio TipoContenidoArchivoRepositorio
    {
        get
        {
            return tipoContenidoArchivoRepositorio ??= new TipoContenidoArchivoRepositorio(contexto);
        }
    }

    public IMetadataEntradaContextoIARepositorio MetadataEntradaContextoIARepositorio
    {
        get
        {
            return metadataEntradaContextoIARepositorio ??= new MetadataEntradaContextoIARepositorio(contexto);
        }
    }

    public IInformacionTecnicaLlamadaIALineaConversacionRepositorio InformacionTecnicaLlamadaIALineaConversacionRepositorio
    {
        get
        {
            return informacionTecnicaLlamadaIALineaConversacionRepositorio ??= new InformacionTecnicaLlamadaIALineaConversacionRepositorio(contexto);
        }
    }

    public ICompactacionContextoConversacionRepositorio CompactacionContextoConversacionRepositorio
    {
        get
        {
            return compactacionContextoConversacionRepositorio ??= new CompactacionContextoConversacionRepositorio(contexto);
        }
    }

    public IEjecucionComandoContextoRepositorio EjecucionComandoContextoRepositorio
    {
        get
        {
            return ejecucionComandoContextoRepositorio ??= new EjecucionComandoContextoRepositorio(contexto);
        }
    }

    public IWebhookReceiptInfobipRepositorio WebhookReceiptInfobipRepositorio
    {
        get
        {
            return webhookReceiptInfobipRepositorio ??= new WebhookReceiptInfobipRepositorio(contexto);
        }
    }

    public IProcesamientoMensajeEntranteInfobipRepositorio ProcesamientoMensajeEntranteInfobipRepositorio
    {
        get
        {
            return procesamientoMensajeEntranteInfobipRepositorio ??=
                new ProcesamientoMensajeEntranteInfobipRepositorio(contexto);
        }
    }

    public IIntentoEnvioMensajeInfobipRepositorio IntentoEnvioMensajeInfobipRepositorio
    {
        get
        {
            return intentoEnvioMensajeInfobipRepositorio ??=
                new IntentoEnvioMensajeInfobipRepositorio(contexto);
        }
    }

    public IInformeEntregaInfobipRepositorio InformeEntregaInfobipRepositorio
    {
        get
        {
            return informeEntregaInfobipRepositorio ??=
                new InformeEntregaInfobipRepositorio(contexto);
        }
    }

    public INotificacionAdministradorRepositorio NotificacionAdministradorRepositorio
    {
        get
        {
            return notificacionAdministradorRepositorio ??=
                new NotificacionAdministradorRepositorio(contexto);
        }
    }

    public IContactoRepositorio ContactoRepositorio
    {
        get
        {
            return contactoRepositorio ??= new ContactoRepositorio(contexto);
        }
    }

    public IDatoContactoRepositorio DatoContactoRepositorio
    {
        get
        {
            return datoContactoRepositorio ??= new DatoContactoRepositorio(contexto);
        }
    }

    public IDireccionContactoRepositorio DireccionContactoRepositorio
    {
        get
        {
            return direccionContactoRepositorio ??= new DireccionContactoRepositorio(contexto);
        }
    }

    public IRespuestaInteractivaMensajeRepositorio RespuestaInteractivaMensajeRepositorio
    {
        get
        {
            return respuestaInteractivaMensajeRepositorio ??=
                new RespuestaInteractivaMensajeRepositorio(contexto);
        }
    }

    public ICampoFormularioMensajeRepositorio CampoFormularioMensajeRepositorio
    {
        get
        {
            return campoFormularioMensajeRepositorio ??=
                new CampoFormularioMensajeRepositorio(contexto);
        }
    }

    public IPedidoMensajeRepositorio PedidoMensajeRepositorio
    {
        get
        {
            return pedidoMensajeRepositorio ??= new PedidoMensajeRepositorio(contexto);
        }
    }

    public IProductoPedidoMensajeRepositorio ProductoPedidoMensajeRepositorio
    {
        get
        {
            return productoPedidoMensajeRepositorio ??=
                new ProductoPedidoMensajeRepositorio(contexto);
        }
    }

    public IConfirmacionPagoMensajeRepositorio ConfirmacionPagoMensajeRepositorio
    {
        get
        {
            return confirmacionPagoMensajeRepositorio ??=
                new ConfirmacionPagoMensajeRepositorio(contexto);
        }
    }

    public IPermisoLlamadaMensajeRepositorio PermisoLlamadaMensajeRepositorio
    {
        get
        {
            return permisoLlamadaMensajeRepositorio ??=
                new PermisoLlamadaMensajeRepositorio(contexto);
        }
    }

    public IAutenticacionMensajeRepositorio AutenticacionMensajeRepositorio
    {
        get
        {
            return autenticacionMensajeRepositorio ??=
                new AutenticacionMensajeRepositorio(contexto);
        }
    }

    public IMensajeInteractivoRepositorio MensajeInteractivoRepositorio
    {
        get
        {
            return mensajeInteractivoRepositorio ??=
                new MensajeInteractivoRepositorio(contexto);
        }
    }

    public IOpcionMensajeRepositorio OpcionMensajeRepositorio
    {
        get
        {
            return opcionMensajeRepositorio ??=
                new OpcionMensajeRepositorio(contexto);
        }
    }

    public IElementoMultimediaContextoRepositorio ElementoMultimediaContextoRepositorio
    {
        get
        {
            return elementoMultimediaContextoRepositorio ??=
                new ElementoMultimediaContextoRepositorio(contexto);
        }
    }

    public Task<int> SaveChangesAsync()
    {
        return contexto.SaveChangesAsync();
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        return contexto.SaveChangesAsync(cancellationToken);
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken)
    {
        if (transaccion is not null)
        {
            throw new InvalidOperationException("Ya existe una transaccion activa.");
        }

        transaccion = await contexto.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken)
    {
        if (transaccion is null)
        {
            throw new InvalidOperationException("No existe una transaccion activa.");
        }

        try
        {
            await transaccion.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaccion.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            await transaccion.DisposeAsync();
            transaccion = null;
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken)
    {
        if (transaccion is null)
        {
            throw new InvalidOperationException("No existe una transaccion activa.");
        }

        try
        {
            await transaccion.RollbackAsync(cancellationToken);
        }
        finally
        {
            await transaccion.DisposeAsync();
            transaccion = null;
        }
    }

    public Task CrearPuntoGuardadoAsync(string nombre, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        return ObtenerTransaccion().CreateSavepointAsync(nombre, cancellationToken);
    }

    public Task RevertirAPuntoGuardadoAsync(string nombre, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        return ObtenerTransaccion().RollbackToSavepointAsync(nombre, cancellationToken);
    }

    public Task LiberarPuntoGuardadoAsync(string nombre, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        return ObtenerTransaccion().ReleaseSavepointAsync(nombre, cancellationToken);
    }

    private IDbContextTransaction ObtenerTransaccion()
    {
        return transaccion
            ?? throw new InvalidOperationException("No existe una transaccion activa.");
    }
}
