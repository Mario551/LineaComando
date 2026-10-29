using System.Data.Common;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Npgsql;

namespace MigracionesE2ETest;

public enum MotorE2E
{
    PostgreSql,
    SqlServer
}

/// <summary>Acceso a la base de datos y utilidades de inspección de esquemas.</summary>
internal static class BaseDatosE2E
{
    public const string VariablePostgreSql = "MENSAJERIA_COMANDOS_CONEXION_POSTGRESQL";
    public const string VariableSqlServer = "MENSAJERIA_COMANDOS_CONEXION_SQLSERVER";
    public const string VariableConservarEsquemas = "PER_TEST_CONSERVAR_ESQUEMAS";

    public const string TablaHistorialLineaComando = "per_migraciones_lineacomando";
    public const string TablaHistorialMensajeria = "per_migraciones_mensajeria";
    public const string TablaHistorialInfobip = "per_migraciones_infobip";
    public const string TablaInformacionTecnica = "per_informacion_tecnica_llamadas_ia_linea_conversacion";

    private static readonly Lazy<bool> PostgreSqlDisponible =
        new(() => ProbarConexion(MotorE2E.PostgreSql));

    private static readonly Lazy<bool> SqlServerDisponible =
        new(() => ProbarConexion(MotorE2E.SqlServer));

    public static string Proveedor(MotorE2E motor) =>
        motor == MotorE2E.PostgreSql ? "postgresql" : "sqlserver";

    public static bool LeerConservarEsquemas() =>
        Environment.GetEnvironmentVariable(VariableConservarEsquemas) == "1";

    public static bool EstaDisponible(MotorE2E motor) =>
        motor == MotorE2E.PostgreSql
            ? PostgreSqlDisponible.Value
            : SqlServerDisponible.Value;

    /// <summary>PostgreSQL debe responder; SQL Server se omite si no responde.</summary>
    public static void SaltarSiNoDisponible(MotorE2E motor)
    {
        if (motor == MotorE2E.SqlServer)
        {
            Assert.SkipUnless(
                EstaDisponible(motor),
                "SQL Server no responde en esta máquina; la prueba se omite.");
            return;
        }

        Assert.True(
            EstaDisponible(motor),
            $"PostgreSQL no responde en esta máquina; revise la variable {VariablePostgreSql}.");
    }

    public static string CadenaConexion(MotorE2E motor)
    {
        string variable = motor == MotorE2E.PostgreSql
            ? VariablePostgreSql
            : VariableSqlServer;
        string? cadena = Environment.GetEnvironmentVariable(variable);

        Assert.False(
            string.IsNullOrWhiteSpace(cadena),
            $"La variable de entorno {variable} es obligatoria para las pruebas E2E.");

        return cadena!;
    }

    public static async Task<bool> ExisteEsquemaAsync(MotorE2E motor, string esquema)
    {
        string sql = motor == MotorE2E.PostgreSql
            ? "SELECT EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = @esquema);"
            : "SELECT CASE WHEN SCHEMA_ID(@esquema) IS NULL THEN 0 ELSE 1 END;";

        long resultado = await EscalarAsync(motor, sql, ("esquema", esquema));
        return resultado != 0;
    }

    public static async Task<bool> ExisteTablaAsync(
        MotorE2E motor,
        string esquema,
        string tabla)
    {
        string sql = motor == MotorE2E.PostgreSql
            ? """
              SELECT COUNT(*)
              FROM information_schema.tables
              WHERE table_schema = @esquema
                AND table_name = @tabla
              """
            : """
              SELECT CASE
                  WHEN OBJECT_ID(QUOTENAME(@esquema) + N'.' + QUOTENAME(@tabla), N'U') IS NULL
                  THEN 0 ELSE 1
              END
              """;

        long resultado = await EscalarAsync(
            motor,
            sql,
            ("esquema", esquema),
            ("tabla", tabla));
        return resultado != 0;
    }

    public static async Task<bool> ExisteColumnaAsync(
        MotorE2E motor,
        string esquema,
        string tabla,
        string columna)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM information_schema.columns
            WHERE table_schema = @esquema
              AND table_name = @tabla
              AND column_name = @columna
            """;

        long resultado = await EscalarAsync(
            motor,
            sql,
            ("esquema", esquema),
            ("tabla", tabla),
            ("columna", columna));
        return resultado != 0;
    }

    public static async Task<long> ContarTablasAsync(MotorE2E motor, string esquema)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM information_schema.tables
            WHERE table_schema = @esquema
            """;

        return await EscalarAsync(motor, sql, ("esquema", esquema));
    }

    public static Task<List<string>> LeerHistorialLineaComandoAsync(
        MotorE2E motor,
        string esquema)
    {
        string columna = motor == MotorE2E.PostgreSql ? "\"scriptname\"" : "[ScriptName]";
        return LeerHistorialAsync(motor, esquema, TablaHistorialLineaComando, columna);
    }

    public static Task<List<string>> LeerHistorialAsync(
        MotorE2E motor,
        string esquema,
        string tabla)
    {
        string columna = motor == MotorE2E.PostgreSql ? "\"MigrationId\"" : "[MigrationId]";
        return LeerHistorialAsync(motor, esquema, tabla, columna);
    }

    public static async Task CrearEsquemaAsync(MotorE2E motor, string esquema)
    {
        if (motor == MotorE2E.PostgreSql)
        {
            await EjecutarAsync(motor, $"CREATE SCHEMA IF NOT EXISTS \"{esquema}\";");
            return;
        }

        const string sql = """
            IF SCHEMA_ID(@esquema) IS NULL
            BEGIN
                DECLARE @crear nvarchar(max) =
                    N'CREATE SCHEMA ' + QUOTENAME(@esquema) + N';';
                EXEC sp_executesql @crear;
            END
            """;

        await EjecutarAsync(motor, sql, ("esquema", esquema));
    }

    /// <summary>Borra el esquema y todos sus objetos. Respeta PER_TEST_CONSERVAR_ESQUEMAS.</summary>
    public static async Task EliminarEsquemaAsync(MotorE2E motor, string esquema)
    {
        if (LeerConservarEsquemas())
        {
            return;
        }

        if (!EstaDisponible(motor))
        {
            return;
        }

        if (motor == MotorE2E.PostgreSql)
        {
            await EjecutarAsync(motor, $"DROP SCHEMA IF EXISTS \"{esquema}\" CASCADE;");
            return;
        }

        const string sql = """
            IF SCHEMA_ID(@esquema) IS NOT NULL
            BEGIN
                DECLARE @sql nvarchar(max) = N'';

                SELECT @sql += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.'
                    + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';'
                FROM sys.foreign_keys fk
                INNER JOIN sys.tables t ON fk.parent_object_id = t.object_id
                WHERE SCHEMA_NAME(t.schema_id) = @esquema;
                EXEC sp_executesql @sql;

                SET @sql = N'';
                SELECT @sql += N'DROP VIEW ' + QUOTENAME(SCHEMA_NAME(o.schema_id)) + N'.'
                    + QUOTENAME(o.name) + N';'
                FROM sys.objects o
                WHERE o.type = 'V' AND SCHEMA_NAME(o.schema_id) = @esquema;
                EXEC sp_executesql @sql;

                SET @sql = N'';
                SELECT @sql += N'DROP FUNCTION ' + QUOTENAME(SCHEMA_NAME(o.schema_id)) + N'.'
                    + QUOTENAME(o.name) + N';'
                FROM sys.objects o
                WHERE o.type IN ('FN', 'IF', 'TF') AND SCHEMA_NAME(o.schema_id) = @esquema;
                EXEC sp_executesql @sql;

                SET @sql = N'';
                SELECT @sql += N'DROP PROCEDURE ' + QUOTENAME(SCHEMA_NAME(o.schema_id)) + N'.'
                    + QUOTENAME(o.name) + N';'
                FROM sys.objects o
                WHERE o.type IN ('P', 'PC') AND SCHEMA_NAME(o.schema_id) = @esquema;
                EXEC sp_executesql @sql;

                SET @sql = N'';
                SELECT @sql += N'DROP TABLE ' + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.'
                    + QUOTENAME(t.name) + N';'
                FROM sys.tables t
                WHERE SCHEMA_NAME(t.schema_id) = @esquema;
                EXEC sp_executesql @sql;

                SET @sql = N'DROP SCHEMA ' + QUOTENAME(@esquema) + N';';
                EXEC sp_executesql @sql;
            END
            """;

        await EjecutarAsync(motor, sql, ("esquema", esquema));
    }

    public static async Task EjecutarAsync(
        MotorE2E motor,
        string sql,
        params (string Nombre, object Valor)[] parametros)
    {
        await using DbConnection conexion = CrearConexion(motor);
        await conexion.OpenAsync();
        await using DbCommand comando = CrearComando(conexion, sql, parametros);
        await comando.ExecuteNonQueryAsync();
    }

    public static async Task<long> EscalarAsync(
        MotorE2E motor,
        string sql,
        params (string Nombre, object Valor)[] parametros)
    {
        await using DbConnection conexion = CrearConexion(motor);
        await conexion.OpenAsync();
        await using DbCommand comando = CrearComando(conexion, sql, parametros);
        object? resultado = await comando.ExecuteScalarAsync();
        return Convert.ToInt64(resultado, CultureInfo.InvariantCulture);
    }

    private static async Task<List<string>> LeerHistorialAsync(
        MotorE2E motor,
        string esquema,
        string tabla,
        string columna)
    {
        string calificada = motor == MotorE2E.PostgreSql
            ? $"\"{esquema}\".\"{tabla}\""
            : $"[{esquema}].[{tabla}]";
        string sql = $"SELECT {columna} FROM {calificada} ORDER BY {columna};";

        List<string> valores = [];
        await using DbConnection conexion = CrearConexion(motor);
        await conexion.OpenAsync();
        await using DbCommand comando = CrearComando(conexion, sql, []);
        await using DbDataReader lector = await comando.ExecuteReaderAsync();

        while (await lector.ReadAsync())
        {
            valores.Add(lector.GetString(0));
        }

        return valores;
    }

    private static DbConnection CrearConexion(MotorE2E motor)
    {
        return motor == MotorE2E.PostgreSql
            ? new NpgsqlConnection(CadenaConexion(motor))
            : new SqlConnection(CadenaConexion(motor));
    }

    private static DbCommand CrearComando(
        DbConnection conexion,
        string sql,
        IReadOnlyList<(string Nombre, object Valor)> parametros)
    {
        DbCommand comando = conexion.CreateCommand();
        comando.CommandText = sql;

        foreach ((string nombre, object valor) in parametros)
        {
            DbParameter parametro = comando.CreateParameter();
            parametro.ParameterName = nombre;
            parametro.Value = valor;
            comando.Parameters.Add(parametro);
        }

        return comando;
    }

    private static bool ProbarConexion(MotorE2E motor)
    {
        string variable = motor == MotorE2E.PostgreSql
            ? VariablePostgreSql
            : VariableSqlServer;
        string? cadena = Environment.GetEnvironmentVariable(variable);

        if (string.IsNullOrWhiteSpace(cadena))
        {
            return false;
        }

        try
        {
            if (motor == MotorE2E.PostgreSql)
            {
                NpgsqlConnectionStringBuilder constructor = new(cadena)
                {
                    Timeout = 3
                };
                using NpgsqlConnection conexion = new(constructor.ConnectionString);
                conexion.Open();
            }
            else
            {
                SqlConnectionStringBuilder constructor = new(cadena)
                {
                    ConnectTimeout = 3
                };
                using SqlConnection conexion = new(constructor.ConnectionString);
                conexion.Open();
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}
