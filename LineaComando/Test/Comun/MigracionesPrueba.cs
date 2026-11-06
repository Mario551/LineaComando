using Microsoft.Data.SqlClient;
using Npgsql;
using PER.Comandos.LineaComandos.Cola.BaseDatos;
using PER.Comandos.LineaComandos.Migraciones;

namespace Comun;

/// <summary>
/// Crea esquemas de base de datos aislados para las pruebas de LineaComando.
/// Cada esquema se migra por completo y se elimina al terminar la prueba
/// (salvo que PER_TEST_CONSERVAR_ESQUEMAS=1), aunque la prueba falle.
/// </summary>
internal static class MigracionesPrueba
{
    public const string VariablePostgreSql = "LINEA_COMANDOS_CONEXION_POSTGRESQL";
    public const string VariableSqlServer = "LINEA_COMANDOS_CONEXION_SQLSERVER";

    public static async Task<EsquemaPrueba> CrearAsync(
        MotorBaseDatosLineaComando motor,
        string componente)
    {
        var cadenaConexion = ObtenerCadenaConexion(motor);
        await ComprobarDisponibleAsync(motor, cadenaConexion);

        var esquema = $"test_lc_{componente}_{Guid.NewGuid():N}";

        var resultado = await new MigradorLineaComando(motor, cadenaConexion, esquema)
            .MigrarAsync();

        if (!resultado.Exitoso)
        {
            throw new InvalidOperationException(
                $"No se pudieron aplicar las migraciones de LineaComando en el esquema {esquema} ({motor}): {resultado.Error}");
        }

        return new EsquemaPrueba(motor, cadenaConexion, esquema);
    }

    private static string ObtenerCadenaConexion(MotorBaseDatosLineaComando motor)
    {
        var variable = motor == MotorBaseDatosLineaComando.PostgreSql
            ? VariablePostgreSql
            : VariableSqlServer;

        var cadenaConexion = Environment.GetEnvironmentVariable(variable);

        if (string.IsNullOrWhiteSpace(cadenaConexion))
        {
            if (motor == MotorBaseDatosLineaComando.SqlServer)
                Assert.Skip($"SQL Server no está configurado: falta la variable {variable}.");

            throw new InvalidOperationException(
                $"La variable de entorno {variable} no está configurada.");
        }

        return cadenaConexion;
    }

    /// <summary>
    /// Comprueba que el motor responde. Si SQL Server no está disponible, la prueba se
    /// omite con el error de conexión (PostgreSQL nunca se omite).
    /// </summary>
    private static async Task ComprobarDisponibleAsync(
        MotorBaseDatosLineaComando motor,
        string cadenaConexion)
    {
        try
        {
            if (motor == MotorBaseDatosLineaComando.PostgreSql)
            {
                await using var conexion = new NpgsqlConnection(cadenaConexion);
                await conexion.OpenAsync();
                await using var comando = new NpgsqlCommand("SELECT 1;", conexion);
                await comando.ExecuteScalarAsync();
                return;
            }

            await using var conexionSql = new SqlConnection(cadenaConexion);
            await conexionSql.OpenAsync();
            await using var comandoSql = new SqlCommand("SELECT 1;", conexionSql);
            await comandoSql.ExecuteScalarAsync();
        }
        catch (Exception ex) when (motor == MotorBaseDatosLineaComando.SqlServer)
        {
            Assert.Skip(
                $"SQL Server no está disponible con {VariableSqlServer}: {ex.GetType().Name}: {ex.Message}");
        }
    }
}

/// <summary>
/// Esquema de prueba aislado. Se borra al terminar (salvo que
/// PER_TEST_CONSERVAR_ESQUEMAS=1), aunque la prueba falle.
/// </summary>
internal sealed class EsquemaPrueba : IAsyncDisposable
{
    public EsquemaPrueba(
        MotorBaseDatosLineaComando motor,
        string cadenaConexion,
        string esquema)
    {
        Motor = motor;
        ConnectionString = cadenaConexion;
        Esquema = esquema;
        Nombres = motor == MotorBaseDatosLineaComando.PostgreSql
            ? NombresBaseDatos.Postgres(esquema)
            : NombresBaseDatos.SqlServer(esquema);
    }

    public string ConnectionString { get; }

    public string Esquema { get; }

    public MotorBaseDatosLineaComando Motor { get; }

    public NombresBaseDatos Nombres { get; }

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
        // Se serializa y se reintenta porque dos borrados concurrentes pueden
        // interbloquearse en las vistas del catalogo.
        string sql = $@"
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
";

        await LimpiezaSqlServer.WaitAsync();
        try
        {
            await using SqlConnection conexion = new(ConnectionString);
            await conexion.OpenAsync();

            for (int intento = 1; ; intento++)
            {
                try
                {
                    await using SqlCommand comando = new(sql, conexion);
                    await comando.ExecuteNonQueryAsync();
                    return;
                }
                catch (SqlException ex) when (ex.Number == 1205 && intento < 8)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(100 * intento));
                }
            }
        }
        finally
        {
            LimpiezaSqlServer.Release();
        }
    }

    private static readonly SemaphoreSlim LimpiezaSqlServer = new(1, 1);

    private async Task EjecutarSqlAsync(string sql)
    {
        if (Motor == MotorBaseDatosLineaComando.PostgreSql)
        {
            await using var conexion = new NpgsqlConnection(ConnectionString);
            await conexion.OpenAsync();
            await using var comando = new NpgsqlCommand(sql, conexion);
            await comando.ExecuteNonQueryAsync();
            return;
        }

        await using var conexionSql = new SqlConnection(ConnectionString);
        await conexionSql.OpenAsync();
        await using var comandoSql = new SqlCommand(sql, conexionSql);
        await comandoSql.ExecuteNonQueryAsync();
    }
}
