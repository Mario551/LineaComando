using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using PER.Mensajeria.Datos.Infobip.Configuracion;

namespace DatosTest.Migraciones.V0;

internal sealed class ContextoInfobipInicializacionDBV0 : DbContext
{
    public ContextoInfobipInicializacionDBV0(
        DbContextOptions<ContextoInfobipInicializacionDBV0> options,
        string esquema)
        : base(options)
    {
        Esquema = esquema;
    }

    public string Esquema { get; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(WebhookReceiptInfobipConfiguracion).Assembly,
            tipo => tipo.Namespace == typeof(WebhookReceiptInfobipConfiguracion).Namespace
                && tipo != typeof(ProcesamientoMensajeEntranteInfobipConfiguracion)
                && tipo != typeof(IntentoEnvioMensajeInfobipConfiguracion)
                // La tabla de informes de entrega llego despues de la linea base v0.
                && tipo != typeof(InformeEntregaInfobipConfiguracion));
        modelBuilder.ApplyConfiguration(
            new ProcesamientoMensajeEntranteInfobipConfiguracion(false));
        modelBuilder.ApplyConfiguration(
            new IntentoEnvioMensajeInfobipConfiguracion(false));
        ConfigurarFechasPorProveedor(modelBuilder);
    }

    private void ConfigurarFechasPorProveedor(ModelBuilder modelBuilder)
    {
        bool esSqlServer = Database.ProviderName?.Contains(
            "SqlServer",
            StringComparison.OrdinalIgnoreCase) == true;
        string tipoFecha = esSqlServer ? "datetime2" : "timestamp without time zone";

        foreach (IMutableEntityType entidad in modelBuilder.Model.GetEntityTypes())
        {
            foreach (IMutableProperty propiedad in entidad.GetProperties())
            {
                Type tipoClr = Nullable.GetUnderlyingType(propiedad.ClrType)
                    ?? propiedad.ClrType;

                if (tipoClr == typeof(DateTime))
                {
                    propiedad.SetColumnType(tipoFecha);
                }
            }
        }
    }
}
