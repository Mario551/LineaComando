using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using PER.Mensajeria.Datos.Infobip.Configuracion;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Infobip.Migraciones;

/// <summary>Mantiene las FK hacia el núcleo en el modelo pero excluye sus tablas de las migraciones.</summary>
public abstract class ContextoMigracionInfobip : DbContext, IContextoConComponenteMigracion
{
    protected ContextoMigracionInfobip(DbContextOptions options, string? esquema)
        : base(options)
    {
        Esquema = string.IsNullOrWhiteSpace(esquema) ? null : esquema;
    }

    public string? Esquema { get; }

    public ComponenteMigracion Componente => ComponenteMigracion.Infobip;

    public IReadOnlyList<string> TablasEsperadas => TablasEsperadasMensajeria.Infobip;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (Esquema is not null)
        {
            modelBuilder.HasDefaultSchema(Esquema);
        }

        bool esSqlServer = ConfiguracionModeloMensajeria.EsSqlServer(this);
        ConfiguracionModeloMensajeria.AplicarNucleo(modelBuilder, esSqlServer, incluirCatalogos: false);

        Type tipoConfiguracionInfobip = typeof(WebhookReceiptInfobipConfiguracion);
        modelBuilder.ApplyConfigurationsFromAssembly(
            tipoConfiguracionInfobip.Assembly,
            tipo => tipo.Namespace == tipoConfiguracionInfobip.Namespace
                && tipo != typeof(ProcesamientoMensajeEntranteInfobipConfiguracion)
                && tipo != typeof(IntentoEnvioMensajeInfobipConfiguracion));
        modelBuilder.ApplyConfiguration(
            new ProcesamientoMensajeEntranteInfobipConfiguracion(incluirRelacionMensaje: true));
        modelBuilder.ApplyConfiguration(
            new IntentoEnvioMensajeInfobipConfiguracion(incluirRelacionEnvioMensaje: true));

        NombresColumnasReservadasInfobip.Aplicar(modelBuilder, esSqlServer);

        ConfiguracionModeloMensajeria.AplicarFechas(
            modelBuilder,
            esSqlServer,
            aplicarValorPorDefectoFechaCreacion: false);

        ExcluirTablasNucleo(modelBuilder);
    }

    private static void ExcluirTablasNucleo(ModelBuilder modelBuilder)
    {
        string espacioNombresNucleo = typeof(DAOMensaje).Namespace!;

        foreach (IMutableEntityType entidad in modelBuilder.Model.GetEntityTypes())
        {
            if (entidad.ClrType.Namespace != espacioNombresNucleo)
            {
                continue;
            }

            string? tabla = entidad.GetTableName();
            if (tabla is not null)
            {
                modelBuilder.Entity(entidad.ClrType)
                    .ToTable(tabla, configuracionTabla => configuracionTabla.ExcludeFromMigrations());
            }
        }
    }
}

public sealed class ContextoMigracionInfobipPostgreSql : ContextoMigracionInfobip
{
    public ContextoMigracionInfobipPostgreSql(
        DbContextOptions<ContextoMigracionInfobipPostgreSql> options,
        string? esquema)
        : base(options, esquema)
    {
    }
}

public sealed class ContextoMigracionInfobipSqlServer : ContextoMigracionInfobip
{
    public ContextoMigracionInfobipSqlServer(
        DbContextOptions<ContextoMigracionInfobipSqlServer> options,
        string? esquema)
        : base(options, esquema)
    {
    }
}
