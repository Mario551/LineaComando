using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Contexto que solo existe para generar y aplicar las migraciones del nucleo.
/// Con <see cref="Esquema"/> nulo el modelo no lleva esquema (generacion); con un
/// esquema, se usa como esquema por defecto (aplicacion en tiempo de ejecucion).
/// </summary>
public abstract class ContextoMigracionMensajeria : DbContext, IContextoConComponenteMigracion
{
    protected ContextoMigracionMensajeria(DbContextOptions options, string? esquema)
        : base(options)
    {
        Esquema = string.IsNullOrWhiteSpace(esquema) ? null : esquema;
    }

    public string? Esquema { get; }

    public ComponenteMigracion Componente => ComponenteMigracion.Mensajeria;

    public IReadOnlyList<string> TablasEsperadas => TablasEsperadasMensajeria.Nucleo;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // El SQL v0 no tiene los indices que EF crea por convencion para cada clave foranea.
        configurationBuilder.Conventions.Remove<ForeignKeyIndexConvention>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (Esquema is not null)
        {
            modelBuilder.HasDefaultSchema(Esquema);
        }

        bool esSqlServer = ConfiguracionModeloMensajeria.EsSqlServer(this);
        ConfiguracionModeloMensajeria.AplicarNucleo(modelBuilder, esSqlServer);
        ConfiguracionModeloMensajeria.AplicarFechas(modelBuilder, esSqlServer);
    }
}

public sealed class ContextoMigracionMensajeriaPostgreSql : ContextoMigracionMensajeria
{
    public ContextoMigracionMensajeriaPostgreSql(
        DbContextOptions<ContextoMigracionMensajeriaPostgreSql> options,
        string? esquema)
        : base(options, esquema)
    {
    }
}

public sealed class ContextoMigracionMensajeriaSqlServer : ContextoMigracionMensajeria
{
    public ContextoMigracionMensajeriaSqlServer(
        DbContextOptions<ContextoMigracionMensajeriaSqlServer> options,
        string? esquema)
        : base(options, esquema)
    {
    }
}
