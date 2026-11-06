using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PER.Comandos.LineaComandos.Builder;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Comando;
using PER.Comandos.LineaComandos.FactoriaComandos;
using PER.Comandos.LineaComandos.Migraciones;
using PER.Comandos.LineaComandos.Registro;

namespace BuilderTest;

public class InicializarLineaComandoVerificacionTest
{
    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task InicializarLineaComando_ConPendientes_DebeFallarConListaYComando(
        MotorBaseDatosLineaComando motor)
    {
        await using EntornoVerificacion entorno = await EntornoVerificacion.CrearAsync(motor);

        var resultado = await entorno.CrearMigrador().MigrarAsync();
        Assert.True(resultado.Exitoso, resultado.Error?.ToString());

        if (motor == MotorBaseDatosLineaComando.PostgreSql)
        {
            await entorno.EjecutarAsync(
                $"DELETE FROM \"{entorno.Esquema}\".{MigradorLineaComando.TablaHistorial} " +
                "WHERE scriptname LIKE '%0002_event_driven%';");
        }
        else
        {
            await entorno.EjecutarAsync(
                $"DELETE FROM [{entorno.Esquema}].[{MigradorLineaComando.TablaHistorial}] " +
                "WHERE ScriptName LIKE '%0002_event_driven%';");
        }

        await using ServiceProvider provider = entorno.CrearProveedor();

        InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.InicializarLineaComandoAsync(TestContext.Current.CancellationToken));

        Assert.Contains(entorno.Esquema, excepcion.Message);
        Assert.Contains("0002_event_driven", excepcion.Message);
        Assert.Contains("./migrar.sh", excepcion.Message);
        Assert.DoesNotContain(entorno.CadenaConexion, excepcion.Message);
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task InicializarLineaComando_EsquemaVacio_DebeFallarConTodas(
        MotorBaseDatosLineaComando motor)
    {
        await using EntornoVerificacion entorno = await EntornoVerificacion.CrearAsync(motor);
        Assert.False(await entorno.ExisteEsquemaAsync());

        await using ServiceProvider provider = entorno.CrearProveedor();

        InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.InicializarLineaComandoAsync(TestContext.Current.CancellationToken));

        Assert.Contains(entorno.Esquema, excepcion.Message);
        Assert.Contains("0001_cola", excepcion.Message);
        Assert.Contains("0002_event_driven", excepcion.Message);
        Assert.False(await entorno.ExisteEsquemaAsync());
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task InicializarLineaComando_AlDia_DebeArrancar(
        MotorBaseDatosLineaComando motor)
    {
        await using EntornoVerificacion entorno = await EntornoVerificacion.CrearAsync(motor);

        var resultado = await entorno.CrearMigrador().MigrarAsync();
        Assert.True(resultado.Exitoso, resultado.Error?.ToString());

        int tablasAntes = await entorno.ContarTablasAsync();

        await using ServiceProvider provider = entorno.CrearProveedor();
        await provider.InicializarLineaComandoAsync(TestContext.Current.CancellationToken);

        int tablasDespues = await entorno.ContarTablasAsync();

        Assert.Equal(tablasAntes, tablasDespues);
    }

    /// <summary>
    /// Esquema aislado por prueba. Se elimina al terminar (salvo que
    /// PER_TEST_CONSERVAR_ESQUEMAS=1), aunque la prueba falle.
    /// </summary>
    private sealed class EntornoVerificacion : IAsyncDisposable
    {
        private EntornoVerificacion(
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

        public static async Task<EntornoVerificacion> CrearAsync(MotorBaseDatosLineaComando motor)
        {
            var cadenaConexion = ObtenerCadenaConexion(motor);
            await ComprobarDisponibleAsync(motor, cadenaConexion);

            return new EntornoVerificacion(
                motor,
                cadenaConexion,
                $"test_lc_ini_{Guid.NewGuid():N}");
        }

        public MigradorLineaComando CrearMigrador()
        {
            return new MigradorLineaComando(Motor, CadenaConexion, Esquema);
        }

        public ServiceProvider CrearProveedor()
        {
            ServiceCollection servicios = new();
            LineaComandoBuilder builder = servicios.AddLineaComando();

            if (Motor == MotorBaseDatosLineaComando.PostgreSql)
                builder.UsePostgresql(CadenaConexion, Esquema);
            else
                builder.UseSqlServer(CadenaConexion, Esquema);

            servicios.AddSingleton(builder);
            servicios.AddSingleton<IRegistroComandos<string, ResultadoComando>>(
                new RegistroComandosVacio());
            servicios.AddSingleton<FactoriaAbstractaComandos<string, ResultadoComando>>();
            servicios.AddSingleton<IFactoriaAbstractaComandos<string, ResultadoComando>>(
                proveedor => proveedor.GetRequiredService<FactoriaAbstractaComandos<string, ResultadoComando>>());

            return servicios.BuildServiceProvider();
        }

        public Task EjecutarAsync(string sql, CancellationToken ct = default)
        {
            return EjecutarComandoAsync(Motor, CadenaConexion, sql, ct);
        }

        public async Task<object?> EscalarAsync(string sql, CancellationToken ct = default)
        {
            await using DbConnection conexion = await AbrirAsync(Motor, CadenaConexion, ct);
            await using DbCommand comando = CrearComando(conexion, sql);
            var valor = await comando.ExecuteScalarAsync(ct);
            return valor is DBNull ? null : valor;
        }

        public async Task<bool> ExisteEsquemaAsync(CancellationToken ct = default)
        {
            var sql = Motor == MotorBaseDatosLineaComando.PostgreSql
                ? $"SELECT EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = '{Esquema}');"
                : $"SELECT CASE WHEN SCHEMA_ID(N'{Esquema}') IS NULL THEN 0 ELSE 1 END;";

            return Convert.ToInt32(await EscalarAsync(sql, ct)) == 1;
        }

        public async Task<int> ContarTablasAsync(CancellationToken ct = default)
        {
            var sql = Motor == MotorBaseDatosLineaComando.PostgreSql
                ? "SELECT count(*) FROM information_schema.tables " +
                  $"WHERE table_schema = '{Esquema}';"
                : "SELECT count(*) FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id " +
                  $"WHERE s.name = N'{Esquema}';";

            return Convert.ToInt32(await EscalarAsync(sql, ct));
        }

        public async ValueTask DisposeAsync()
        {
            if (Environment.GetEnvironmentVariable("PER_TEST_CONSERVAR_ESQUEMAS") == "1")
                return;

            if (Motor == MotorBaseDatosLineaComando.PostgreSql)
            {
                await EjecutarAsync($"DROP SCHEMA IF EXISTS \"{Esquema}\" CASCADE;");
                return;
            }

            // SQL Server: primero FK, despues tablas, despues funciones y procedimientos.
            await EjecutarAsync($@"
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

        private static string ObtenerCadenaConexion(MotorBaseDatosLineaComando motor)
        {
            var variable = motor == MotorBaseDatosLineaComando.PostgreSql
                ? "LINEA_COMANDOS_CONEXION_POSTGRESQL"
                : "LINEA_COMANDOS_CONEXION_SQLSERVER";

            string? cadena = Environment.GetEnvironmentVariable(variable);
            if (string.IsNullOrWhiteSpace(cadena))
            {
                if (motor == MotorBaseDatosLineaComando.SqlServer)
                    Assert.Skip($"SQL Server no está configurado: falta la variable {variable}.");

                throw new InvalidOperationException(
                    $"La variable de entorno {variable} no está configurada.");
            }

            return cadena;
        }

        private static async Task ComprobarDisponibleAsync(
            MotorBaseDatosLineaComando motor,
            string cadenaConexion)
        {
            try
            {
                await using DbConnection conexion = await AbrirAsync(motor, cadenaConexion, CancellationToken.None);
                await using DbCommand comando = CrearComando(conexion, "SELECT 1;");
                await comando.ExecuteScalarAsync();
            }
            catch (Exception ex) when (motor == MotorBaseDatosLineaComando.SqlServer)
            {
                Assert.Skip(
                    $"SQL Server no está disponible con LINEA_COMANDOS_CONEXION_SQLSERVER: {ex.GetType().Name}: {ex.Message}");
            }
        }

        private static async Task EjecutarComandoAsync(
            MotorBaseDatosLineaComando motor,
            string cadenaConexion,
            string sql,
            CancellationToken ct)
        {
            await using DbConnection conexion = await AbrirAsync(motor, cadenaConexion, ct);
            await using DbCommand comando = CrearComando(conexion, sql);
            await comando.ExecuteNonQueryAsync(ct);
        }

        private static async Task<DbConnection> AbrirAsync(
            MotorBaseDatosLineaComando motor,
            string cadenaConexion,
            CancellationToken ct)
        {
            DbConnection conexion = motor == MotorBaseDatosLineaComando.PostgreSql
                ? new NpgsqlConnection(cadenaConexion)
                : new SqlConnection(cadenaConexion);

            await conexion.OpenAsync(ct);
            return conexion;
        }

        private static DbCommand CrearComando(DbConnection conexion, string sql)
        {
            DbCommand comando = conexion.CreateCommand();
            comando.CommandText = sql;
            return comando;
        }
    }

    private sealed class RegistroComandosVacio : IRegistroComandos<string, ResultadoComando>
    {
        public IDictionary<string, MetadatosComando> ComandosRegistrados { get; } =
            new Dictionary<string, MetadatosComando>();

        public Task<IEnumerable<MetadatosComando>> ObtenerComandosRegistradosAsync(
            CancellationToken token = default)
        {
            return Task.FromResult<IEnumerable<MetadatosComando>>([]);
        }

        public Task ConstruirFactoriaAsync(
            IFactoriaAbstractaComandos<string, ResultadoComando> factoria,
            CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        public Task RegistrarComandoAsync(
            MetadatosComando metadatos,
            IComandoCreador<string, ResultadoComando> comandoCreador,
            CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        public Task EliminarRegistroComandoAsync(
            string rutaComando,
            CancellationToken token = default)
        {
            return Task.CompletedTask;
        }
    }
}
