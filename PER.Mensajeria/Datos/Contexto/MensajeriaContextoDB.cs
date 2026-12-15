using PER.Mensajeria.Datos.Infobip.Configuracion;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.Infobip.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace PER.Mensajeria.Datos.Contexto;

public class MensajeriaContextoDB : DbContext, IContextoConEsquema
{
    private readonly ConfiguracionMensajeriaContextoDB configuracion;

    public MensajeriaContextoDB(DbContextOptions<MensajeriaContextoDB> options)
        : this(options, null)
    {
    }

    public MensajeriaContextoDB(DbContextOptions<MensajeriaContextoDB> options, ConfiguracionMensajeriaContextoDB? configuracion) : base(options)
    {
        this.configuracion = configuracion ?? new ConfiguracionMensajeriaContextoDB();
    }

    /// <summary>Esquema del modelo; forma parte de la clave de cache del modelo de EF.</summary>
    public string? Esquema => configuracion.Esquema;

    public DbSet<DAOCanalComunicacion> CanalesComunicacion { get; set; }
    public DbSet<DAOCuentaCanal> CuentasCanal { get; set; }
    public DbSet<DAOConversacion> Conversaciones { get; set; }
    public DbSet<DAOConversacionParticipante> ConversacionesParticipantes { get; set; }
    public DbSet<DAOParticipanteConversacion> ParticipantesConversacion { get; set; }
    public DbSet<DAOTipoParticipanteConversacion> TiposParticipanteConversacion { get; set; }
    public DbSet<DAOLineaConversacion> LineasConversacion { get; set; }
    public DbSet<DAOCompactacionContextoConversacion> CompactacionesContextoConversacion { get; set; }
    public DbSet<DAOMensaje> Mensajes { get; set; }
    public DbSet<DAODireccionMensaje> DireccionesMensaje { get; set; }
    public DbSet<DAOTipoMensaje> TiposMensaje { get; set; }
    public DbSet<DAOTipoDatoContacto> TiposDatoContacto { get; set; }
    public DbSet<DAOContacto> Contactos { get; set; }
    public DbSet<DAODatoContacto> DatosContacto { get; set; }
    public DbSet<DAODireccionContacto> DireccionesContacto { get; set; }
    public DbSet<DAOMensajeInteractivo> MensajesInteractivos { get; set; }
    public DbSet<DAOOpcionMensaje> OpcionesMensaje { get; set; }
    public DbSet<DAORespuestaInteractivaMensaje> RespuestasInteractivasMensaje { get; set; }
    public DbSet<DAOCampoFormularioMensaje> CamposFormularioMensaje { get; set; }
    public DbSet<DAOPedidoMensaje> PedidosMensaje { get; set; }
    public DbSet<DAOProductoPedidoMensaje> ProductosPedidoMensaje { get; set; }
    public DbSet<DAOConfirmacionPagoMensaje> ConfirmacionesPagoMensaje { get; set; }
    public DbSet<DAOPermisoLlamadaMensaje> PermisosLlamadaMensaje { get; set; }
    public DbSet<DAOAutenticacionMensaje> AutenticacionesMensaje { get; set; }
    public DbSet<DAOArchivoMensaje> ArchivosMensaje { get; set; }
    public DbSet<DAOEstadoPreparacionArchivo> EstadosPreparacionArchivo { get; set; }
    public DbSet<DAOTipoContenidoArchivo> TiposContenidoArchivo { get; set; }
    public DbSet<DAOProcesamientoInternoMensaje> ProcesamientosInternosMensaje { get; set; }
    public DbSet<DAOTipoProcesamientoInternoMensaje> TiposProcesamientoInternoMensaje { get; set; }
    public DbSet<DAOEstadoProcesamientoInternoMensaje> EstadosProcesamientoInternoMensaje { get; set; }
    public DbSet<DAORolContextoIA> RolesContextoIA { get; set; }
    public DbSet<DAOTipoEntradaContextoIA> TiposEntradaContextoIA { get; set; }
    public DbSet<DAOMetadataEntradaContextoIA> MetadataEntradasContextoIA { get; set; }
    public DbSet<DAOElementoMultimediaContexto> ElementosMultimediaContexto { get; set; }
    public DbSet<DAOInformacionTecnicaLlamadaIALineaConversacion> InformacionTecnicaLlamadasIALineaConversacion { get; set; }
    public DbSet<DAOEstadoEjecucionComandoContexto> EstadosEjecucionComandoContexto { get; set; }
    public DbSet<DAOEjecucionComandoContexto> EjecucionesComandoContexto { get; set; }
    public DbSet<DAOEnvioMensaje> EnviosMensaje { get; set; }
    public DbSet<DAOEstadoEnvioMensaje> EstadosEnvioMensaje { get; set; }
    public DbSet<DAOTipoNotificacionAdministrador> TiposNotificacionAdministrador { get; set; }
    public DbSet<DAOEstadoNotificacionAdministrador> EstadosNotificacionAdministrador { get; set; }
    public DbSet<DAONotificacionAdministrador> NotificacionesAdministrador { get; set; }
    public DbSet<DAODatoNotificacionAdministrador> DatosNotificacionAdministrador { get; set; }
    public DbSet<WebhookReceiptInfobip> WebhookReceiptsInfobip { get; set; }
    public DbSet<MessageTypeInfobip> MessageTypesInfobip { get; set; }
    public DbSet<InboundMessageInfobip> InboundMessagesInfobip { get; set; }
    public DbSet<MessageContextInfobip> MessageContextsInfobip { get; set; }
    public DbSet<MessageReferralInfobip> MessageReferralsInfobip { get; set; }
    public DbSet<TextMessageInfobip> TextMessagesInfobip { get; set; }
    public DbSet<LocationMessageInfobip> LocationMessagesInfobip { get; set; }
    public DbSet<ImageMessageInfobip> ImageMessagesInfobip { get; set; }
    public DbSet<DocumentMessageInfobip> DocumentMessagesInfobip { get; set; }
    public DbSet<AudioMessageInfobip> AudioMessagesInfobip { get; set; }
    public DbSet<VideoMessageInfobip> VideoMessagesInfobip { get; set; }
    public DbSet<VoiceMessageInfobip> VoiceMessagesInfobip { get; set; }
    public DbSet<ContactMessageInfobip> ContactMessagesInfobip { get; set; }
    public DbSet<InfectedContentMessageInfobip> InfectedContentMessagesInfobip { get; set; }
    public DbSet<ButtonMessageInfobip> ButtonMessagesInfobip { get; set; }
    public DbSet<StickerMessageInfobip> StickerMessagesInfobip { get; set; }
    public DbSet<InteractiveButtonReplyMessageInfobip> InteractiveButtonReplyMessagesInfobip { get; set; }
    public DbSet<InteractiveListReplyMessageInfobip> InteractiveListReplyMessagesInfobip { get; set; }
    public DbSet<FlowReplyMessageInfobip> FlowReplyMessagesInfobip { get; set; }
    public DbSet<PaymentConfirmationMessageInfobip> PaymentConfirmationMessagesInfobip { get; set; }
    public DbSet<CallPermissionReplyMessageInfobip> CallPermissionReplyMessagesInfobip { get; set; }
    public DbSet<InThreadAuthenticationReplyMessageInfobip> InThreadAuthenticationReplyMessagesInfobip { get; set; }
    public DbSet<OrderMessageInfobip> OrderMessagesInfobip { get; set; }
    public DbSet<ReactionMessageInfobip> ReactionMessagesInfobip { get; set; }
    public DbSet<UnsupportedMessageInfobip> UnsupportedMessagesInfobip { get; set; }
    public DbSet<SharedContactInfobip> SharedContactsInfobip { get; set; }
    public DbSet<ContactAddressInfobip> ContactAddressesInfobip { get; set; }
    public DbSet<ContactEmailInfobip> ContactEmailsInfobip { get; set; }
    public DbSet<ContactPhoneInfobip> ContactPhonesInfobip { get; set; }
    public DbSet<ContactUrlInfobip> ContactUrlsInfobip { get; set; }
    public DbSet<OrderProductItemInfobip> OrderProductItemsInfobip { get; set; }
    public DbSet<FlowResponseNodeInfobip> FlowResponseNodesInfobip { get; set; }
    public DbSet<DAOEstadoProcesamientoMensajeEntranteInfobip> EstadosProcesamientoMensajeEntranteInfobip { get; set; }
    public DbSet<DAOProcesamientoMensajeEntranteInfobip> ProcesamientosMensajeEntranteInfobip { get; set; }
    public DbSet<DAOEstadoIntentoEnvioMensajeInfobip> EstadosIntentoEnvioMensajeInfobip { get; set; }
    public DbSet<DAOIntentoEnvioMensajeInfobip> IntentosEnvioMensajeInfobip { get; set; }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // El SQL v0 no tiene los índices de FK que EF crea por convención; el modelo debe coincidir con las migraciones.
        configurationBuilder.Conventions.Remove<ForeignKeyIndexConvention>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (!string.IsNullOrWhiteSpace(configuracion.Esquema))
        {
            modelBuilder.HasDefaultSchema(configuracion.Esquema);
        }

        bool esSqlServer = Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) == true;
        ConfiguracionModeloMensajeria.AplicarNucleo(modelBuilder, esSqlServer);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(WebhookReceiptInfobipConfiguracion).Assembly,
            tipo => tipo.Namespace == typeof(WebhookReceiptInfobipConfiguracion).Namespace);
        NombresColumnasReservadasInfobip.Aplicar(modelBuilder, esSqlServer);

        ConfiguracionModeloMensajeria.AplicarFechas(modelBuilder, esSqlServer);
    }
}
