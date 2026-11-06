using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using PER.Mensajeria.Datos.Infobip.Configuracion;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Infobip.Migraciones;

/// <summary>
/// Contexto que solo existe para generar y aplicar las migraciones de Infobip.
/// Aplica las relaciones de Infobip hacia el nucleo para que las FK formen parte
/// del modelo, pero excluye de las migraciones todas las tablas del nucleo.
/// </summary>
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

        // Se aplican las configuraciones del nucleo para que las tablas referenciadas
        // tengan su nombre y columnas reales (per_mensajes, per_envios_mensaje); luego
        // se excluyen todas las tablas del nucleo de las migraciones de Infobip.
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
