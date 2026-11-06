using System.Data.Common;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Npgsql;
using PER.Comandos.LineaComandos.Migraciones;
using PER.Mensajeria.Datos.Migraciones;
using Xunit;

namespace Comun;

/// <summary>
/// Esquema de base de datos propiedad de una prueba. Se crea migrado y, al liberarlo,
/// se elimina por completo para no dejar residuos entre ejecuciones.
/// </summary>
public sealed class EsquemaPruebaMensajeria : IAsyncDisposable
{
    private int _liberado;

    internal EsquemaPruebaMensajeria(
        MotorBaseDatosMigracion motor,
        string esquema,
        string connectionStringBase,
        bool conservarEsquema)
    {
        Motor = motor;
        Esquema = esquema;
        ConnectionStringBase = connectionStringBase;
        ConservarEsquema = conservarEsquema;

        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            NpgsqlConnectionStringBuilder constructor = new(connectionStringBase)
            {
                SearchPath = esquema
            };
            ConnectionString = constructor.ConnectionString;
        }
        else
        {
            ConnectionString = connectionStringBase;
        }
    }

    public MotorBaseDatosMigracion Motor { get; }

    public string Esquema { get; }

    public string ConnectionStringBase { get; }

    /// <summary>Cadena de conexion con el esquema de la prueba ya fijado (SearchPath en PostgreSQL).</summary>
    public string ConnectionString { get; }

    /// <summary>
    /// Si es cierto, <see cref="DisposeAsync"/> no elimina el esquema. Lo usan las pruebas
    /// que necesitan conservarlo para inspeccionarlo despues.
    /// </summary>
    public bool ConservarEsquema { get; }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _liberado, 1) != 0)
        {
            return;
        }

        if (ConservarEsquema || MigracionesPrueba.LeerConservarEsquemas())
        {
            return;
        }

        // Cada prueba usa una cadena de conexion distinta (SearchPath propio), por lo que
        // Npgsql crea un pool por esquema. Si no se vacia, cada pool conserva su conexion
        // fisica y las suites con muchas pruebas agotan max_connections del servidor.
        if (Motor == MotorBaseDatosMigracion.PostgreSql)
        {
            using NpgsqlConnection conexion = new(ConnectionString);
            NpgsqlConnection.ClearPool(conexion);
        }

        await MigracionesPrueba.EliminarEsquemaAsync(Motor, Esquema);
    }
}

/// <summary>
/// Utilidad comun de las pruebas con base de datos: crea un esquema aislado por prueba,
/// aplica las migraciones que necesite y lo elimina al terminar, aunque la prueba falle.
/// </summary>
public static class MigracionesPrueba
{
    public const string VariablePostgreSql = "MENSAJERIA_COMANDOS_CONEXION_POSTGRESQL";
    public const string VariableSqlServer = "MENSAJERIA_COMANDOS_CONEXION_SQLSERVER";
    public const string VariableConservarEsquemas = "PER_TEST_CONSERVAR_ESQUEMAS";

    private static readonly Lazy<bool> PostgreSqlDisponible =
        new(() => ProbarConexion(MotorBaseDatosMigracion.PostgreSql));

    private static readonly Lazy<bool> SqlServerDisponible =
        new(() => ProbarConexion(MotorBaseDatosMigracion.SqlServer));

    public static IEnumerable<object[]> Motores
    {
        get
        {
            yield return [MotorBaseDatosMigracion.PostgreSql];
            yield return [MotorBaseDatosMigracion.SqlServer];
        }
    }

    public static bool EstaDisponible(MotorBaseDatosMigracion motor)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? PostgreSqlDisponible.Value
            : SqlServerDisponible.Value;
    }

    /// <summary>
    /// Crea <c>test_msj_{componente}_{Guid:N}</c>, aplica las migraciones del nucleo y,
    /// opcionalmente, las de Infobip y/o LineaComando. Si SQL Server no responde, omite
    /// la prueba de forma visible con <see cref="Skip"/>.
    /// </summary>
    public static async Task<EsquemaPruebaMensajeria> CrearAsync(
        MotorBaseDatosMigracion motor,
        string componente,
        bool incluirInfobip = false,
        bool incluirLineaComando = false,
        string? migracionDestino = null,
        bool? conservarEsquema = null,
        CancellationToken ct = default)
    {
        SaltarSiNoDisponible(motor);

        string connectionStringBase = CadenaConexion(motor);
        string esquema = $"test_msj_{NormalizarComponente(componente)}_{Guid.NewGuid():N}";
        EsquemaPruebaMensajeria resultado = new(
            motor,
            esquema,
            connectionStringBase,
            conservarEsquema ?? LeerConservarEsquemas());

        try
        {
            MigradorMensajeria migrador = new();
            if (migracionDestino is null)
            {
                await migrador.MigrarAsync(
                    motor,
                    connectionStringBase,
                    esquema,
                    incluirInfobip,
                    ct);
            }
            else
            {
                await migrador.MigrarHastaAsync(
                    motor,
                    connectionStringBase,
                    esquema,
                    ComponenteMigracion.Mensajeria,
                    migracionDestino,
                    ct);

                if (incluirInfobip)
                {
                    // Infobip solo tiene la migracion inicial; se aplica por el mismo camino
                    // para no completar el nucleo mas alla del destino pedido.
                    await migrador.MigrarHastaAsync(
                        motor,
                        connectionStringBase,
                        esquema,
                        ComponenteMigracion.Infobip,
                        "0000_Inicial",
                        ct);
                }
            }

            if (incluirLineaComando)
            {
                ResultadoMigracionLineaComando resultadoLineaComando =
                    await new MigradorLineaComando(
                        AMotorLineaComando(motor),
                        connectionStringBase,
                        esquema)
                    .MigrarAsync(ct);

                if (!resultadoLineaComando.Exitoso)
                {
                    throw new InvalidOperationException(
                        $"No se pudieron aplicar las migraciones de LineaComando en el esquema "
                        + $"'{esquema}' (script {resultadoLineaComando.ScriptFallido}): "
                        + resultadoLineaComando.Error);
                }
            }
        }
        catch
        {
            await EliminarEsquemaAsync(motor, esquema, forzar: true);
            throw;
        }

        return resultado;
    }

    /// <summary>
    /// Atajo para las pruebas de migraciones: lleva un esquema ya existente hasta la
    /// migracion indicada del nucleo (por ejemplo <c>0001_CachedTokens</c>).
    /// </summary>
    public static Task AplicarHastaAsync(
        MotorBaseDatosMigracion motor,
        string esquema,
        string migracionDestino,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(esquema);
        return new MigradorMensajeria().MigrarHastaAsync(
            motor,
            CadenaConexion(motor),
            esquema,
            ComponenteMigracion.Mensajeria,
            migracionDestino,
            ct);
    }

    /// <summary>Indica si el esquema existe en la base de datos.</summary>
    public static async Task<bool> ExisteEsquemaAsync(
        MotorBaseDatosMigracion motor,
        string esquema)
    {
        string sql = motor == MotorBaseDatosMigracion.PostgreSql
            ? "SELECT EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = @esquema);"
            : "SELECT CASE WHEN SCHEMA_ID(@esquema) IS NULL THEN 0 ELSE 1 END;";

        long resultado = await EscalarAsync(motor, CadenaConexion(motor), sql, ("esquema", esquema));
        return resultado != 0;
    }

    /// <summary>Indica si una tabla del esquema tiene la columna indicada.</summary>
    public static async Task<bool> ColumnaExisteAsync(
        MotorBaseDatosMigracion motor,
        string esquema,
        string tabla,
        string columna)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @esquema
              AND TABLE_NAME = @tabla
              AND COLUMN_NAME = @columna
            """;

        long resultado = await EscalarAsync(
            motor,
            CadenaConexion(motor),
            sql,
            ("esquema", esquema),
            ("tabla", tabla),
            ("columna", columna));
        return resultado != 0;
    }

    /// <summary>
    /// Elimina el esquema y todo su contenido. Salvo que se fuerce o que la variable
    /// <see cref="VariableConservarEsquemas"/> valga 1, en cuyo caso no hace nada.
    /// </summary>
    public static async Task EliminarEsquemaAsync(
        MotorBaseDatosMigracion motor,
        string esquema,
        bool forzar = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(esquema);
        if (!forzar && LeerConservarEsquemas())
        {
            return;
        }

        if (!EstaDisponible(motor))
        {
            // Si el motor no responde no hay nada que borrar y no queremos tapar el
            // error original de la prueba con otro de conexion.
            return;
        }

        string cadena = CadenaConexion(motor);

        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            await using NpgsqlConnection conexion = new(cadena);
            await conexion.OpenAsync();
            await using NpgsqlCommand comando = new(
                $"DROP SCHEMA IF EXISTS {esquema} CASCADE;",
                conexion);
            await comando.ExecuteNonQueryAsync();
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

        // Varias clases de prueba eliminan sus esquemas en paralelo. Si dos borrados
        // coinciden, SQL Server puede elegir uno como victima de interbloqueo en las
        // vistas del catalogo; se serializa el borrado y se reintenta por si choca con
        // la creacion o migracion de otro esquema.
        await LimpiezaSqlServer.WaitAsync();
        try
        {
            await using SqlConnection conexionSqlServer = new(cadena);
            await conexionSqlServer.OpenAsync();
            await EjecutarConReintentoAsync(conexionSqlServer, sql, esquema);
        }
        finally
        {
            LimpiezaSqlServer.Release();
        }
    }

    private static readonly SemaphoreSlim LimpiezaSqlServer = new(1, 1);

    private static async Task EjecutarConReintentoAsync(
        SqlConnection conexion,
        string sql,
        string esquema)
    {
        for (int intento = 1; ; intento++)
        {
            try
            {
                await using SqlCommand comando = new(sql, conexion);
                comando.Parameters.AddWithValue("esquema", esquema);
                await comando.ExecuteNonQueryAsync();
                return;
            }
            catch (SqlException ex) when (ex.Number == 1205 && intento < 8)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100 * intento));
            }
        }
    }

    /// <summary>Cadena de conexion base leida de la variable de entorno del motor.</summary>
    public static string CadenaConexion(MotorBaseDatosMigracion motor)
    {
        string variable = motor == MotorBaseDatosMigracion.PostgreSql
            ? VariablePostgreSql
            : VariableSqlServer;
        string? cadena = Environment.GetEnvironmentVariable(variable);

        Assert.False(
            string.IsNullOrWhiteSpace(cadena),
            $"La variable de entorno {variable} es obligatoria para las pruebas con base de datos.");

        return cadena!;
    }

    /// <summary>Ejecuta una sentencia sobre la base de datos del motor.</summary>
    public static async Task EjecutarAsync(
        MotorBaseDatosMigracion motor,
        string sql,
        params (string Nombre, object Valor)[] parametros)
    {
        await using DbConnection conexion = CrearConexion(motor);
        await conexion.OpenAsync();
        await using DbCommand comando = CrearComando(conexion, sql, parametros);
        await comando.ExecuteNonQueryAsync();
    }

    /// <summary>Ejecuta una sentencia y devuelve el primer valor como entero largo.</summary>
    public static async Task<long> EscalarAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string sql,
        params (string Nombre, object Valor)[] parametros)
    {
        await using DbConnection conexion = motor == MotorBaseDatosMigracion.PostgreSql
            ? new NpgsqlConnection(cadena)
            : new SqlConnection(cadena);
        await conexion.OpenAsync();
        await using DbCommand comando = CrearComando(conexion, sql, parametros);
        object? resultado = await comando.ExecuteScalarAsync();
        return Convert.ToInt64(resultado, CultureInfo.InvariantCulture);
    }

    public static string Calificado(
        MotorBaseDatosMigracion motor,
        string esquema,
        string objeto)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? $"{esquema}.{objeto}"
            : $"[{esquema}].[{objeto}]";
    }

    public static MotorBaseDatosLineaComando AMotorLineaComando(MotorBaseDatosMigracion motor)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? MotorBaseDatosLineaComando.PostgreSql
            : MotorBaseDatosLineaComando.SqlServer;
    }

    /// <summary>Omite la prueba si SQL Server no responde en esta maquina.</summary>
    public static void SaltarSiNoDisponible(MotorBaseDatosMigracion motor)
    {
        if (motor == MotorBaseDatosMigracion.SqlServer)
        {
            Skip.If(
                !EstaDisponible(motor),
                "SQL Server no responde en esta maquina; la prueba se omite.");
            return;
        }

        Assert.True(
            EstaDisponible(motor),
            "PostgreSQL no responde en esta maquina; revise la variable "
            + $"{VariablePostgreSql}.");
    }

    private static DbConnection CrearConexion(MotorBaseDatosMigracion motor)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? new NpgsqlConnection(CadenaConexion(motor))
            : new SqlConnection(CadenaConexion(motor));
    }

    private static DbCommand CrearComando(
        DbConnection conexion,
        string sql,
        params (string Nombre, object Valor)[] parametros)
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

    public static bool LeerConservarEsquemas()
    {
        return Environment.GetEnvironmentVariable(VariableConservarEsquemas) == "1";
    }

    private static string NormalizarComponente(string componente)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(componente);
        char[] caracteres = componente
            .Trim()
            .ToLowerInvariant()
            .Select(caracter => caracter is (>= 'a' and <= 'z') or (>= '0' and <= '9')
                ? caracter
                : '_')
            .ToArray();
        string normalizado = new(caracteres);

        // Los identificadores de PostgreSQL admiten como maximo 63 caracteres.
        return normalizado.Length <= 20 ? normalizado : normalizado[..20];
    }

    private static bool ProbarConexion(MotorBaseDatosMigracion motor)
    {
        string? cadena = Environment.GetEnvironmentVariable(
            motor == MotorBaseDatosMigracion.PostgreSql
                ? VariablePostgreSql
                : VariableSqlServer);
        if (string.IsNullOrWhiteSpace(cadena))
        {
            return false;
        }

        try
        {
            if (motor == MotorBaseDatosMigracion.PostgreSql)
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
