using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using PER.Mensajeria.Datos.Configuracion;

namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Configuracion comun del nucleo de mensajeria. La comparten el contexto de la
/// aplicacion y los contextos que solo existen para generar/aplicar migraciones,
/// de modo que sus modelos no se desincronicen.
/// </summary>
internal static class ConfiguracionModeloMensajeria
{
    public static void AplicarNucleo(
        ModelBuilder modelBuilder,
        bool esSqlServer,
        bool incluirCatalogos = true)
    {
        modelBuilder.ApplyConfiguration(new CanalComunicacionConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new CuentaCanalConfiguracion());
        modelBuilder.ApplyConfiguration(new ConversacionConfiguracion());
        modelBuilder.ApplyConfiguration(new ConversacionParticipanteConfiguracion());
        modelBuilder.ApplyConfiguration(new ParticipanteConversacionConfiguracion());
        modelBuilder.ApplyConfiguration(new TipoParticipanteConversacionConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new LineaConversacionConfiguracion(esSqlServer));
        modelBuilder.ApplyConfiguration(new CompactacionContextoConversacionConfiguracion());
        modelBuilder.ApplyConfiguration(new MensajeConfiguracion(esSqlServer));
        modelBuilder.ApplyConfiguration(new DireccionMensajeConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new TipoMensajeConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new TipoDatoContactoConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new ContactoConfiguracion());
        modelBuilder.ApplyConfiguration(new DatoContactoConfiguracion());
        modelBuilder.ApplyConfiguration(new DireccionContactoConfiguracion());
        modelBuilder.ApplyConfiguration(new MensajeInteractivoConfiguracion());
        modelBuilder.ApplyConfiguration(new OpcionMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new RespuestaInteractivaMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new CampoFormularioMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new PedidoMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new ProductoPedidoMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new ConfirmacionPagoMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new PermisoLlamadaMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new AutenticacionMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new ArchivoMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new EstadoPreparacionArchivoConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new TipoContenidoArchivoConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new ProcesamientoInternoMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new TipoProcesamientoInternoMensajeConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new EstadoProcesamientoInternoMensajeConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new RolContextoIAConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new TipoEntradaContextoIAConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new MetadataEntradaContextoIAConfiguracion());
        modelBuilder.ApplyConfiguration(new InformacionTecnicaLlamadaIALineaConversacionConfiguracion());
        modelBuilder.ApplyConfiguration(new EstadoEjecucionComandoContextoConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new EjecucionComandoContextoConfiguracion(esSqlServer));
        modelBuilder.ApplyConfiguration(new EnvioMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new EstadoEnvioMensajeConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new TipoNotificacionAdministradorConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new EstadoNotificacionAdministradorConfiguracion(incluirCatalogos));
        modelBuilder.ApplyConfiguration(new NotificacionAdministradorConfiguracion());
        modelBuilder.ApplyConfiguration(new DatoNotificacionAdministradorConfiguracion());
    }

    public static void AplicarFechas(
        ModelBuilder modelBuilder,
        bool esSqlServer,
        bool aplicarValorPorDefectoFechaCreacion = true)
    {
        string tipoFecha = esSqlServer ? "datetime2" : "timestamp without time zone";
        string fechaActual = esSqlServer ? "GETDATE()" : "LOCALTIMESTAMP";

        foreach (IMutableEntityType entidad in modelBuilder.Model.GetEntityTypes())
        {
            foreach (IMutableProperty propiedad in entidad.GetProperties())
            {
                Type tipoClr = Nullable.GetUnderlyingType(propiedad.ClrType) ?? propiedad.ClrType;

                if (tipoClr != typeof(DateTime))
                {
                    continue;
                }

                propiedad.SetColumnType(tipoFecha);

                if (aplicarValorPorDefectoFechaCreacion && propiedad.Name == "FechaCreacion")
                {
                    propiedad.SetDefaultValueSql(fechaActual);
                }
            }
        }
    }

    public static bool EsSqlServer(DbContext contexto)
    {
        return contexto.Database.ProviderName?.Contains(
            "SqlServer",
            StringComparison.OrdinalIgnoreCase) == true;
    }
}
