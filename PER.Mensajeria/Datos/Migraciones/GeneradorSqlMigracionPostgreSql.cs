using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations;

namespace PER.Mensajeria.Datos.Migraciones;

public sealed class GeneradorSqlMigracionPostgreSql : NpgsqlMigrationsSqlGenerator
{
    // NpgsqlMigrationsSqlGenerator solo expone este constructor, que es API interna de EF.
#pragma warning disable EF1001
    public GeneradorSqlMigracionPostgreSql(
        MigrationsSqlGeneratorDependencies dependencies,
        INpgsqlSingletonOptions npgsqlOptions)
        : base(dependencies, npgsqlOptions)
    {
    }
#pragma warning restore EF1001

    public override IReadOnlyList<MigrationCommand> Generate(
        IReadOnlyList<MigrationOperation> operations,
        IModel? model = null,
        MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
    {
        string? esquema = ObtenerEsquema();
        string? esquemaDelimitado = string.IsNullOrWhiteSpace(esquema)
            ? null
            : Dependencies.SqlGenerationHelper.DelimitIdentifier(esquema);

        IReadOnlyList<MigrationOperation> conEsquema = ResolverSqlConEsquema(
            operations,
            esquemaDelimitado);

        if (string.IsNullOrWhiteSpace(esquema))
        {
            return base.Generate(conEsquema, model, options);
        }

        using CalificadorEsquemaMigracion calificador = CalificadorEsquemaMigracion.Aplicar(
            conEsquema,
            esquema,
            out IReadOnlyList<MigrationOperation> calificadas);

        // InsertData se resuelve por tabla y esquema; el modelo de la migración no tiene esquema, así que se usa el del contexto.
        IModel? modelo = Dependencies.CurrentContext.Context.Model;
        return base.Generate(calificadas, modelo, options);
    }

    private string? ObtenerEsquema()
    {
        return (Dependencies.CurrentContext.Context as IContextoConEsquema)?.Esquema;
    }

    private IReadOnlyList<MigrationOperation> ResolverSqlConEsquema(
        IReadOnlyList<MigrationOperation> operaciones,
        string? esquemaDelimitado)
    {
        List<MigrationOperation> resultado = new(operaciones.Count);

        foreach (MigrationOperation operacion in operaciones)
        {
            if (operacion is SqlOperation sql
                && sql.Sql.Contains(SqlMigracion.MarcadorEsquema, StringComparison.Ordinal))
            {
                resultado.Add(new SqlOperation
                {
                    Sql = SqlMigracion.ResolverMarcadorEsquema(
                        sql.Sql,
                        esquemaDelimitado),
                    SuppressTransaction = sql.SuppressTransaction
                });
                continue;
            }

            resultado.Add(operacion);
        }

        return resultado;
    }
}
