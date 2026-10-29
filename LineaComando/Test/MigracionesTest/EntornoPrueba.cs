using PER.Comandos.LineaComandos.Migraciones;

namespace MigracionesTest;

/// <summary>
/// Un esquema de prueba aislado. Se borra al terminar (salvo que
/// PER_TEST_CONSERVAR_ESQUEMAS=1), aunque la prueba falle.
/// </summary>
internal sealed class EntornoPrueba : IAsyncDisposable
{
    private EntornoPrueba(
        MotorBaseDatosLineaComando motor,
        string cadenaConexion,
        string esquema)
    {
        Motor = motor;
        CadenaConexion = cadenaConexion;
        Esquema = esquema;
    }

    public MotorBaseDatosLineaComando Motor { get; }

    public string CadenaConexion { get; }

    public string Esquema { get; }

    public static async Task<EntornoPrueba> CrearAsync(MotorBaseDatosLineaComando motor)
    {
        var cadenaConexion = ConexionPruebas.Obtener(motor);
        await ConexionPruebas.ComprobarDisponibleAsync(motor, cadenaConexion);

        return new EntornoPrueba(
            motor,
            cadenaConexion,
            $"test_lc_mig_{Guid.NewGuid():N}");
    }

    public MigradorLineaComando CrearMigrador()
    {
        return new MigradorLineaComando(Motor, CadenaConexion, Esquema);
    }

    public Task EjecutarSqlAsync(string sql, CancellationToken ct = default)
    {
        return EjecutorBaseDatos.EjecutarAsync(Motor, CadenaConexion, sql, ct);
    }

    public Task<object?> EscalarAsync(string sql, CancellationToken ct = default)
    {
        return EjecutorBaseDatos.EscalarAsync(Motor, CadenaConexion, sql, ct);
    }

    public Task<List<string?[]>> ConsultarAsync(string sql, CancellationToken ct = default)
    {
        return EjecutorBaseDatos.ConsultarAsync(Motor, CadenaConexion, sql, ct);
    }

    public Task<List<string>> ConsultarTextoAsync(string sql, CancellationToken ct = default)
    {
        return EjecutorBaseDatos.ConsultarTextoAsync(Motor, CadenaConexion, sql, ct);
    }

    public async Task<bool> ExisteTablaAsync(string tabla, CancellationToken ct = default)
    {
        var sql = Motor == MotorBaseDatosLineaComando.PostgreSql
            ? $"SELECT EXISTS (SELECT 1 FROM information_schema.tables " +
              $"WHERE table_schema = '{Esquema}' AND table_name = '{tabla}');"
            : $"SELECT CASE WHEN OBJECT_ID(N'[{Esquema}].[{tabla}]', N'U') IS NULL THEN 0 ELSE 1 END;";

        var valor = await EscalarAsync(sql, ct);
        return Convert.ToInt32(valor) == 1;
    }

    public async Task<bool> ExisteEsquemaAsync(CancellationToken ct = default)
    {
        var sql = Motor == MotorBaseDatosLineaComando.PostgreSql
            ? $"SELECT EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = '{Esquema}');"
            : $"SELECT CASE WHEN SCHEMA_ID(N'{Esquema}') IS NULL THEN 0 ELSE 1 END;";

        var valor = await EscalarAsync(sql, ct);
        return Convert.ToInt32(valor) == 1;
    }

    public async Task<List<string>> LeerHistorialAsync(CancellationToken ct = default)
    {
        var tabla = MigradorLineaComando.TablaHistorial;

        var sql = Motor == MotorBaseDatosLineaComando.PostgreSql
            ? $"SELECT scriptname FROM \"{Esquema}\".\"{tabla}\";"
            : $"SELECT ScriptName FROM [{Esquema}].[{tabla}];";

        return await ConsultarTextoAsync(sql, ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (Environment.GetEnvironmentVariable("PER_TEST_CONSERVAR_ESQUEMAS") == "1")
            return;

        await EliminarEsquemaAsync();
    }

    private async Task EliminarEsquemaAsync()
    {
        if (Motor == MotorBaseDatosLineaComando.PostgreSql)
        {
            await EjecutarSqlAsync($"DROP SCHEMA IF EXISTS \"{Esquema}\" CASCADE;");
            return;
        }

        // SQL Server: primero FK, despues tablas, despues funciones y procedimientos.
        await EjecutarSqlAsync($@"
DECLARE @sql NVARCHAR(MAX) = N'';

SELECT @sql += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name)
    + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';'
FROM sys.foreign_keys fk
JOIN sys.tables t ON t.object_id = fk.parent_object_id
WHERE t.schema_id = SCHEMA_ID(N'{Esquema}');

IF @sql <> N'' EXEC sp_executesql @sql;

SET @sql = N'';

SELECT @sql += N'DROP TABLE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N';'
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE s.name = N'{Esquema}';

IF @sql <> N'' EXEC sp_executesql @sql;

SET @sql = N'';

SELECT @sql += N'DROP ' + CASE WHEN o.type IN ('FN', 'IF', 'TF') THEN N'FUNCTION' ELSE N'PROCEDURE' END
    + N' ' + QUOTENAME(s.name) + N'.' + QUOTENAME(o.name) + N';'
FROM sys.objects o
JOIN sys.schemas s ON s.schema_id = o.schema_id
WHERE s.name = N'{Esquema}' AND o.type IN ('FN', 'IF', 'TF', 'P');

IF @sql <> N'' EXEC sp_executesql @sql;

IF SCHEMA_ID(N'{Esquema}') IS NOT NULL EXEC(N'DROP SCHEMA [{Esquema}]');
");
    }
}
