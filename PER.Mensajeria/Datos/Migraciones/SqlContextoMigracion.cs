using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace PER.Mensajeria.Datos.Migraciones;

// Usa la conexion de EF, que abre/cierra y toma la transaccion actual; ExecuteSqlRaw no
// sirve porque formatea las llaves del SQL aunque no haya parametros.
internal static class SqlContextoMigracion
{
    public static void Ejecutar(DbContext contexto, string sql)
    {
        Comando(contexto, sql).ExecuteNonQuery(Parametros(contexto, null));
    }

    public static Task EjecutarAsync(DbContext contexto, string sql, CancellationToken cancellationToken)
    {
        return Comando(contexto, sql).ExecuteNonQueryAsync(Parametros(contexto, null), cancellationToken);
    }

    public static HashSet<string> LeerTextos(DbContext contexto, string sql, params object[] parametros)
    {
        RawSqlCommand comando = contexto.GetService<IRawSqlCommandBuilder>().Build(sql, parametros);
        using RelationalDataReader lector = comando.RelationalCommand.ExecuteReader(
            Parametros(contexto, comando.ParameterValues));

        HashSet<string> textos = new(StringComparer.OrdinalIgnoreCase);
        while (lector.Read())
        {
            textos.Add(lector.DbDataReader.GetString(0));
        }

        return textos;
    }

    public static async Task<HashSet<string>> LeerTextosAsync(
        DbContext contexto,
        string sql,
        CancellationToken cancellationToken,
        params object[] parametros)
    {
        RawSqlCommand comando = contexto.GetService<IRawSqlCommandBuilder>().Build(sql, parametros);
        await using RelationalDataReader lector = await comando.RelationalCommand.ExecuteReaderAsync(
            Parametros(contexto, comando.ParameterValues),
            cancellationToken);

        HashSet<string> textos = new(StringComparer.OrdinalIgnoreCase);
        while (await lector.ReadAsync(cancellationToken))
        {
            textos.Add(lector.DbDataReader.GetString(0));
        }

        return textos;
    }

    private static IRelationalCommand Comando(DbContext contexto, string sql)
    {
        return contexto.GetService<IRawSqlCommandBuilder>().Build(sql);
    }

    private static RelationalCommandParameterObject Parametros(
        DbContext contexto,
        IReadOnlyDictionary<string, object?>? valores)
    {
        return new RelationalCommandParameterObject(
            contexto.GetService<IRelationalConnection>(),
            valores,
            null,
            contexto,
            contexto.GetService<IRelationalCommandDiagnosticsLogger>(),
            CommandSource.Migrations);
    }
}
