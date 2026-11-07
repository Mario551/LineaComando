using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Update;

namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Generador SQL de SQL Server que inyecta el esquema del contexto en las operaciones
/// de una migracion generada sin esquema.
/// </summary>
public sealed class GeneradorSqlMigracionSqlServer : SqlServerMigrationsSqlGenerator
{
    public GeneradorSqlMigracionSqlServer(
        MigrationsSqlGeneratorDependencies dependencies,
        ICommandBatchPreparer commandBatchPreparer)
        : base(dependencies, commandBatchPreparer)
    {
    }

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

        // Las operaciones InsertData se resuelven contra el modelo por nombre de tabla y
        // esquema. El modelo objetivo de la migracion se genero sin esquema, asi que se
        // usa el modelo del contexto actual, que ya tiene el esquema del destino.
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
