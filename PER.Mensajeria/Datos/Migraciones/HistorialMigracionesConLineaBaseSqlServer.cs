using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.SqlServer.Migrations.Internal;
using Microsoft.EntityFrameworkCore.Storage;

namespace PER.Mensajeria.Datos.Migraciones;

// Estas clases heredan del repositorio de historial del proveedor, que EF marca como
// API interna (EF1001). Es la unica forma de reutilizar sus scripts y de decidir la
// linea base al leer las migraciones aplicadas, igual que se hace en los generadores SQL.
#pragma warning disable EF1001
public class HistorialMigracionesConLineaBaseSqlServer : SqlServerHistoryRepository
{
    public HistorialMigracionesConLineaBaseSqlServer(HistoryRepositoryDependencies dependencies)
        : base(dependencies)
    {
    }

    /// <summary>
    /// En modo de solo lectura la linea base se simula sin crear la tabla de historial
    /// ni insertar filas. Lo usa la verificacion del arranque.
    /// </summary>
    protected virtual bool SoloLectura => false;

    public override IReadOnlyList<HistoryRow> GetAppliedMigrations()
    {
        LineaBaseHistorialMigraciones.ExigirEsquema(Dependencies.CurrentContext.Context);
        return LineaBaseHistorialMigraciones.Completar(
            this,
            Dependencies.CurrentContext.Context,
            base.GetAppliedMigrations(),
            SoloLectura);
    }

    public override Task<IReadOnlyList<HistoryRow>> GetAppliedMigrationsAsync(
        CancellationToken cancellationToken = default)
    {
        return CompletarAsync(cancellationToken);
    }

    public override void Create()
    {
        AsegurarEsquema(Dependencies.CurrentContext.Context, Dependencies.SqlGenerationHelper);
        base.Create();
    }

    public override async Task CreateAsync(CancellationToken cancellationToken = default)
    {
        await AsegurarEsquemaAsync(
            Dependencies.CurrentContext.Context,
            Dependencies.SqlGenerationHelper,
            cancellationToken);
        await base.CreateAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<HistoryRow>> CompletarAsync(CancellationToken cancellationToken)
    {
        LineaBaseHistorialMigraciones.ExigirEsquema(Dependencies.CurrentContext.Context);
        IReadOnlyList<HistoryRow> aplicadas = await base.GetAppliedMigrationsAsync(cancellationToken);
        return await LineaBaseHistorialMigraciones.CompletarAsync(
            this,
            Dependencies.CurrentContext.Context,
            aplicadas,
            SoloLectura,
            cancellationToken);
    }

    private static void AsegurarEsquema(
        DbContext contexto,
        Microsoft.EntityFrameworkCore.Storage.ISqlGenerationHelper generador)
    {
        string? esquema = (contexto as IContextoConEsquema)?.Esquema;
        if (string.IsNullOrWhiteSpace(esquema))
        {
            return;
        }

        string literal = esquema.Replace("'", "''", StringComparison.Ordinal);
        string sql = $"IF SCHEMA_ID(N'{literal}') IS NULL EXEC(N'CREATE SCHEMA {generador.DelimitIdentifier(esquema)}');";
        Ejecutar(contexto, sql);
    }

    private static async Task AsegurarEsquemaAsync(
        DbContext contexto,
        Microsoft.EntityFrameworkCore.Storage.ISqlGenerationHelper generador,
        CancellationToken cancellationToken)
    {
        string? esquema = (contexto as IContextoConEsquema)?.Esquema;
        if (string.IsNullOrWhiteSpace(esquema))
        {
            return;
        }

        string literal = esquema.Replace("'", "''", StringComparison.Ordinal);
        string sql = $"IF SCHEMA_ID(N'{literal}') IS NULL EXEC(N'CREATE SCHEMA {generador.DelimitIdentifier(esquema)}');";
        await EjecutarAsync(contexto, sql, cancellationToken);
    }

    private static void Ejecutar(DbContext contexto, string sql)
    {
        DbConnection conexion = contexto.Database.GetDbConnection();
        bool cerrar = conexion.State != System.Data.ConnectionState.Open;
        if (cerrar)
        {
            conexion.Open();
        }

        try
        {
            using DbCommand comando = conexion.CreateCommand();
            comando.CommandText = sql;
            comando.Transaction = contexto.Database.CurrentTransaction?.GetDbTransaction();
            comando.ExecuteNonQuery();
        }
        finally
        {
            if (cerrar)
            {
                conexion.Close();
            }
        }
    }

    private static async Task EjecutarAsync(
        DbContext contexto,
        string sql,
        CancellationToken cancellationToken)
    {
        DbConnection conexion = contexto.Database.GetDbConnection();
        bool cerrar = conexion.State != System.Data.ConnectionState.Open;
        if (cerrar)
        {
            await conexion.OpenAsync(cancellationToken);
        }

        try
        {
            await using DbCommand comando = conexion.CreateCommand();
            comando.CommandText = sql;
            comando.Transaction = contexto.Database.CurrentTransaction?.GetDbTransaction();
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (cerrar)
            {
                await conexion.CloseAsync();
            }
        }
    }
}

/// <summary>
/// Variante de solo lectura: simula la linea base sin escribir en la base.
/// </summary>
public sealed class HistorialMigracionesSoloLecturaSqlServer
    : HistorialMigracionesConLineaBaseSqlServer
{
    public HistorialMigracionesSoloLecturaSqlServer(HistoryRepositoryDependencies dependencies)
        : base(dependencies)
    {
    }

    protected override bool SoloLectura => true;
}
#pragma warning restore EF1001
