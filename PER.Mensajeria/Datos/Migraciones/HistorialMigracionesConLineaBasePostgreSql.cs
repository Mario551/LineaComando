using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations.Internal;

namespace PER.Mensajeria.Datos.Migraciones;

#pragma warning disable EF1001 // NpgsqlHistoryRepository es API interna de EF
public class HistorialMigracionesConLineaBasePostgreSql : NpgsqlHistoryRepository
{
    public HistorialMigracionesConLineaBasePostgreSql(HistoryRepositoryDependencies dependencies)
        : base(dependencies)
    {
    }

    protected virtual bool SoloLectura => false;

    private DbContext Contexto => Dependencies.CurrentContext.Context;

    public override IReadOnlyList<HistoryRow> GetAppliedMigrations()
    {
        LineaBaseHistorialMigraciones.ExigirEsquema(Contexto);
        return LineaBaseHistorialMigraciones.Completar(this, Contexto, base.GetAppliedMigrations(), SoloLectura);
    }

    public override async Task<IReadOnlyList<HistoryRow>> GetAppliedMigrationsAsync(
        CancellationToken cancellationToken = default)
    {
        LineaBaseHistorialMigraciones.ExigirEsquema(Contexto);
        IReadOnlyList<HistoryRow> aplicadas = await base.GetAppliedMigrationsAsync(cancellationToken);
        return await LineaBaseHistorialMigraciones.CompletarAsync(
            this,
            Contexto,
            aplicadas,
            SoloLectura,
            cancellationToken);
    }

    public override void Create()
    {
        LineaBaseHistorialMigraciones.CrearEsquema(Contexto, SqlCrearEsquema);
        base.Create();
    }

    public override async Task CreateAsync(CancellationToken cancellationToken = default)
    {
        await LineaBaseHistorialMigraciones.CrearEsquemaAsync(Contexto, SqlCrearEsquema, cancellationToken);
        await base.CreateAsync(cancellationToken);
    }

    private string SqlCrearEsquema(string esquema)
    {
        string identificador = Dependencies.SqlGenerationHelper.DelimitIdentifier(esquema);
        return $"CREATE SCHEMA IF NOT EXISTS {identificador};";
    }
}

public sealed class HistorialMigracionesSoloLecturaPostgreSql
    : HistorialMigracionesConLineaBasePostgreSql
{
    public HistorialMigracionesSoloLecturaPostgreSql(HistoryRepositoryDependencies dependencies)
        : base(dependencies)
    {
    }

    protected override bool SoloLectura => true;
}
#pragma warning restore EF1001
