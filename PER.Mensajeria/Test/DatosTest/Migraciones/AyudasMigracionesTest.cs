using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Comun;
using Npgsql;
using PER.Mensajeria.Datos.Infobip.Migraciones;
using PER.Mensajeria.Datos.Migraciones;
using DatosTest.Migraciones.V0;

namespace DatosTest.Migraciones;

/// <summary>
/// Utilidades comunes de las pruebas de migraciones: cadena de conexion, ciclo de vida
/// del esquema de prueba y creacion del esquema "v0" con los inicializadores actuales.
/// </summary>
internal static class AyudasMigracionesTest
{
    private static readonly Lazy<bool> PostgreSqlDisponible = new(() => ProbarConexion(MotorBaseDatosMigracion.PostgreSql));
    private static readonly Lazy<bool> SqlServerDisponible = new(() => ProbarConexion(MotorBaseDatosMigracion.SqlServer));

    public static bool EstaDisponible(MotorBaseDatosMigracion motor)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? PostgreSqlDisponible.Value
            : SqlServerDisponible.Value;
    }

    public static string CadenaConexion(MotorBaseDatosMigracion motor)
    {
        string variable = VariableConexion(motor);
        string? cadena = Environment.GetEnvironmentVariable(variable);
        Assert.False(
            string.IsNullOrWhiteSpace(cadena),
            $"La variable de entorno {variable} es obligatoria para validar las migraciones.");
        return MigracionesPrueba.ConEsperaAmplia(motor, cadena!);
    }

    public static string NuevoEsquema()
    {
        return $"test_mig_{Guid.NewGuid():N}";
    }

    /// <summary>
    /// Ejecuta la prueba y elimina siempre su esquema. Si el cuerpo y la limpieza
    /// fallan a la vez se conservan los dos errores, para no tapar el fallo original
    /// con el del borrado.
    /// </summary>
    public static async Task ConEsquemaAsync(
        MotorBaseDatosMigracion motor,
        string esquema,
        Func<Task> prueba)
    {
        Exception? errorPrueba = null;
        try
        {
            await prueba();
        }
        catch (Exception error)
        {
            errorPrueba = error;
        }

        try
        {
            await EliminarEsquemaAsync(motor, esquema);
        }
        catch (Exception errorLimpieza)
        {
            if (errorPrueba is null)
            {
                throw;
            }

            throw new AggregateException(
                $"La prueba del esquema '{esquema}' fallo y su limpieza tambien.",
                errorPrueba,
                errorLimpieza);
        }

        if (errorPrueba is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(errorPrueba).Throw();
        }
    }

    /// <summary>
    /// Elimina el esquema con la implementacion comun de <see cref="MigracionesPrueba"/>:
    /// un unico punto que serializa los borrados de SQL Server entre si y con las
    /// migraciones.
    /// </summary>
    public static Task EliminarEsquemaAsync(
        MotorBaseDatosMigracion motor,
        string esquema)
    {
        return MigracionesPrueba.EliminarEsquemaAsync(motor, esquema);
    }

    public static Task MigrarSoloInicialAsync(
        MotorBaseDatosMigracion motor,
        string esquema)
    {
        return MigracionesPrueba.ConMigracionSqlServerAsync(motor, async () =>
        {
            string cadena = CadenaConexion(motor);

            await using (DbContext contextoMensajeria = CrearContextoMensajeria(motor, cadena, esquema))
            {
                await contextoMensajeria.GetService<IMigrator>()
                    .MigrateAsync(ObtenerIdInicial(contextoMensajeria));
            }

            await using DbContext contextoInfobip = CrearContextoInfobip(motor, cadena, esquema);
            await contextoInfobip.GetService<IMigrator>()
                .MigrateAsync(ObtenerIdInicial(contextoInfobip));
        });
    }

    public static Task CrearEsquemaAsync(
        MotorBaseDatosMigracion motor,
        string esquema)
    {
        string sql = motor == MotorBaseDatosMigracion.PostgreSql
            ? $"CREATE SCHEMA IF NOT EXISTS {esquema};"
            : $"IF SCHEMA_ID(N'{esquema}') IS NULL EXEC(N'CREATE SCHEMA [{esquema}]');";
        return MigracionesPrueba.ConDdlSqlServerAsync(
            motor,
            () => EjecutarAsync(motor, CadenaConexion(motor), sql));
    }

    public static Task CrearEsquemaV0Async(
        MotorBaseDatosMigracion motor,
        string esquema,
        bool incluirInfobip,
        bool quitarCachedTokens)
    {
        return MigracionesPrueba.ConDdlSqlServerAsync(
            motor,
            () => FixtureEsquemaV0.CrearAsync(
                motor,
                CadenaConexion(motor),
                esquema,
                incluirInfobip,
                quitarCachedTokens));
    }

    public static async Task EjecutarAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string sql)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            await using NpgsqlConnection conexion = new(cadena);
            await conexion.OpenAsync();
            await using NpgsqlCommand comando = new(sql, conexion);
            await comando.ExecuteNonQueryAsync();
            return;
        }

        await using SqlConnection conexionSqlServer = new(cadena);
        await conexionSqlServer.OpenAsync();
        await using SqlCommand comandoSqlServer = new(sql, conexionSqlServer);
        await comandoSqlServer.ExecuteNonQueryAsync();
    }

    public static async Task<long> EscalarAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string sql,
        params (string Nombre, object Valor)[] parametros)
    {
        await using System.Data.Common.DbConnection conexion = motor == MotorBaseDatosMigracion.PostgreSql
            ? new NpgsqlConnection(cadena)
            : new SqlConnection(cadena);
        await conexion.OpenAsync();
        await using System.Data.Common.DbCommand comando = conexion.CreateCommand();
        comando.CommandText = sql;

        foreach ((string nombre, object valor) in parametros)
        {
            System.Data.Common.DbParameter parametro = comando.CreateParameter();
            parametro.ParameterName = nombre;
            parametro.Value = valor;
            comando.Parameters.Add(parametro);
        }

        object? resultado = await comando.ExecuteScalarAsync();
        return Convert.ToInt64(resultado, System.Globalization.CultureInfo.InvariantCulture);
    }

    public static async Task<List<string>> LeerTablasAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        await using System.Data.Common.DbConnection conexion = motor == MotorBaseDatosMigracion.PostgreSql
            ? new NpgsqlConnection(cadena)
            : new SqlConnection(cadena);
        await conexion.OpenAsync();
        await using System.Data.Common.DbCommand comando = conexion.CreateCommand();
        comando.CommandText = """
            SELECT TABLE_NAME
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_SCHEMA = @esquema
              AND TABLE_TYPE = 'BASE TABLE'
            ORDER BY TABLE_NAME
            """;
        System.Data.Common.DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = "@esquema";
        parametro.Value = esquema;
        comando.Parameters.Add(parametro);

        List<string> tablas = [];
        await using System.Data.Common.DbDataReader lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            tablas.Add(lector.GetString(0));
        }

        return tablas;
    }

    public static string Calificado(
        MotorBaseDatosMigracion motor,
        string esquema,
        string tabla)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? $"{esquema}.{tabla}"
            : $"[{esquema}].[{tabla}]";
    }

    private static string ObtenerIdInicial(DbContext contexto)
    {
        return contexto.GetService<IMigrationsAssembly>()
            .Migrations
            .Keys
            .Single(clave => clave.EndsWith("_0000_Inicial", StringComparison.Ordinal));
    }

    private static DbContext CrearContextoMensajeria(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptionsBuilder<ContextoMigracionMensajeriaPostgreSql> builder = new();
            OpcionesContextoMigracion.Configurar(
                builder,
                motor,
                cadena,
                esquema,
                OpcionesContextoMigracion.TablaHistorialMensajeria);
            return new ContextoMigracionMensajeriaPostgreSql(builder.Options, esquema);
        }

        DbContextOptionsBuilder<ContextoMigracionMensajeriaSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            cadena,
            esquema,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
        return new ContextoMigracionMensajeriaSqlServer(builderSqlServer.Options, esquema);
    }

    private static DbContext CrearContextoInfobip(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptionsBuilder<ContextoMigracionInfobipPostgreSql> builder = new();
            OpcionesContextoMigracion.Configurar(
                builder,
                motor,
                cadena,
                esquema,
                OpcionesContextoMigracion.TablaHistorialInfobip);
            return new ContextoMigracionInfobipPostgreSql(builder.Options, esquema);
        }

        DbContextOptionsBuilder<ContextoMigracionInfobipSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            cadena,
            esquema,
            OpcionesContextoMigracion.TablaHistorialInfobip);
        return new ContextoMigracionInfobipSqlServer(builderSqlServer.Options, esquema);
    }

    private static string VariableConexion(MotorBaseDatosMigracion motor)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? "MENSAJERIA_COMANDOS_CONEXION_POSTGRESQL"
            : "MENSAJERIA_COMANDOS_CONEXION_SQLSERVER";
    }

    private static bool ProbarConexion(MotorBaseDatosMigracion motor)
    {
        string? cadena = Environment.GetEnvironmentVariable(VariableConexion(motor));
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
