using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;
using PER.Mensajeria.Datos.Infobip.Migraciones;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest;

public class ContextosMigracionDatosTest
{
    /// <summary>
    /// SQL Server puede no estar disponible en la maquina de pruebas. La prueba esta
    /// escrita para los dos motores; la fila de SQL Server solo se ejecuta si el servidor
    /// responde, para no convertir la falta de infraestructura en un fallo de codigo.
    /// </summary>
    public static IEnumerable<object[]> MotoresDisponibles()
    {
        yield return [MotorBaseDatosMigracion.PostgreSql];

        if (SqlServerDisponible())
        {
            yield return [MotorBaseDatosMigracion.SqlServer];
        }
    }

    [Theory]
    [MemberData(nameof(MotoresDisponibles))]
    public async Task ContextosMigracion_SqlGeneradoEnEsquemaDePrueba_DebeCrearTablasYFK(
        MotorBaseDatosMigracion motor)
    {
        string cadenaConexion = LeerCadenaConexion(motor);
        string esquema = $"test_mig_{Guid.NewGuid():N}";

        try
        {
            List<string> tablasEsperadas = await CrearEstructuraAsync(motor, esquema);

            Assert.NotEmpty(tablasEsperadas);

            int tablasCreadas = await ContarTablasAsync(motor, cadenaConexion, esquema, tablasEsperadas);
            Assert.Equal(tablasEsperadas.Count, tablasCreadas);

            int llavesForaneasInfobip = await ContarLlavesForaneasAsync(
                motor,
                cadenaConexion,
                esquema,
                ["per_fk_proc_entrada_infobip_mensaje", "per_fk_intento_envio_infobip_envio"]);
            Assert.Equal(2, llavesForaneasInfobip);

            int tablasFueraDelEsquema = await ContarTablasAsync(
                motor,
                cadenaConexion,
                EsquemaPorDefecto(motor),
                tablasEsperadas);
            Assert.Equal(0, tablasFueraDelEsquema);
        }
        finally
        {
            await LimpiarEsquemaAsync(motor, cadenaConexion, esquema);
        }
    }

    private static async Task<List<string>> CrearEstructuraAsync(
        MotorBaseDatosMigracion motor,
        string esquema)
    {
        using ContextoMigracionMensajeria contextoNucleo = CrearContextoMensajeria(motor, null);
        using ContextoMigracionInfobip contextoInfobip = CrearContextoInfobip(motor, null);

        IRelationalModel modeloNucleo = ObtenerModeloRelacional(contextoNucleo);
        IRelationalModel modeloInfobip = ObtenerModeloRelacional(contextoInfobip);
        IReadOnlyList<MigrationOperation> operacionesNucleo = contextoNucleo
            .GetService<IMigrationsModelDiffer>()
            .GetDifferences(null, modeloNucleo);
        IReadOnlyList<MigrationOperation> operacionesInfobip = contextoInfobip
            .GetService<IMigrationsModelDiffer>()
            .GetDifferences(null, modeloInfobip);
        List<MigrationOperation> operaciones = operacionesNucleo
            .Concat(operacionesInfobip)
            .ToList();

        // Cada componente genera con el modelo de su propio contexto: las operaciones
        // de datos (HasData) de Infobip necesitan las entidades de Infobip en el modelo.
        using ContextoMigracionMensajeria destinoNucleo = CrearContextoMensajeria(motor, esquema);
        using ContextoMigracionInfobip destinoInfobip = CrearContextoInfobip(motor, esquema);
        IReadOnlyList<MigrationCommand> comandos = destinoNucleo
            .GetService<IMigrationsSqlGenerator>()
            .Generate(operacionesNucleo, destinoNucleo.GetService<IDesignTimeModel>().Model)
            .Concat(destinoInfobip
                .GetService<IMigrationsSqlGenerator>()
                .Generate(operacionesInfobip, destinoInfobip.GetService<IDesignTimeModel>().Model))
            .ToList();

        foreach (MigrationCommand comando in comandos)
        {
            if (!string.IsNullOrWhiteSpace(comando.CommandText))
            {
                string sql = motor == MotorBaseDatosMigracion.SqlServer
                    ? AjustarIdentificadoresReservadosSqlServer(comando.CommandText)
                    : comando.CommandText;
                await destinoNucleo.Database.ExecuteSqlRawAsync(sql);
            }
        }

        return operaciones
            .OfType<CreateTableOperation>()
            .Select(operacion => operacion.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IRelationalModel ObtenerModeloRelacional(DbContext contexto)
    {
        return contexto.GetService<IDesignTimeModel>().Model.GetRelationalModel();
    }

    /// <summary>
    /// Las configuraciones de Infobip usan fragmentos SQL sin delimitar para "key" y
    /// "action", que SQL Server reserva. Se delimitan al generar el esquema en este motor.
    /// </summary>
    private static string AjustarIdentificadoresReservadosSqlServer(string sql)
    {
        return sql
            .Replace("key IS", "[key] IS", StringComparison.Ordinal)
            .Replace("action IS", "[action] IS", StringComparison.Ordinal)
            .Replace("action IN", "[action] IN", StringComparison.Ordinal);
    }

    private static ContextoMigracionMensajeria CrearContextoMensajeria(
        MotorBaseDatosMigracion motor,
        string? esquema)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptionsBuilder<ContextoMigracionMensajeriaPostgreSql> builder = new();
            OpcionesContextoMigracion.Configurar(
                builder,
                motor,
                LeerCadenaConexion(motor),
                esquema,
                OpcionesContextoMigracion.TablaHistorialMensajeria);
            return new ContextoMigracionMensajeriaPostgreSql(builder.Options, esquema);
        }

        DbContextOptionsBuilder<ContextoMigracionMensajeriaSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            LeerCadenaConexion(motor),
            esquema,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
        return new ContextoMigracionMensajeriaSqlServer(builderSqlServer.Options, esquema);
    }

    private static ContextoMigracionInfobip CrearContextoInfobip(
        MotorBaseDatosMigracion motor,
        string? esquema)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptionsBuilder<ContextoMigracionInfobipPostgreSql> builder = new();
            OpcionesContextoMigracion.Configurar(
                builder,
                motor,
                LeerCadenaConexion(motor),
                esquema,
                OpcionesContextoMigracion.TablaHistorialInfobip);
            return new ContextoMigracionInfobipPostgreSql(builder.Options, esquema);
        }

        DbContextOptionsBuilder<ContextoMigracionInfobipSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            LeerCadenaConexion(motor),
            esquema,
            OpcionesContextoMigracion.TablaHistorialInfobip);
        return new ContextoMigracionInfobipSqlServer(builderSqlServer.Options, esquema);
    }

    private static async Task<int> ContarTablasAsync(
        MotorBaseDatosMigracion motor,
        string cadenaConexion,
        string esquema,
        IReadOnlyCollection<string> tablas)
    {
        if (tablas.Count == 0)
        {
            return 0;
        }

        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            string sql = """
                SELECT COUNT(*)
                FROM information_schema.tables
                WHERE table_schema = @esquema
                  AND table_name = ANY(@tablas)
                """;
            await using NpgsqlConnection conexion = new(cadenaConexion);
            await conexion.OpenAsync();
            await using NpgsqlCommand comando = new(sql, conexion);
            comando.Parameters.AddWithValue("esquema", esquema);
            comando.Parameters.AddWithValue("tablas", tablas.ToArray());
            return Convert.ToInt32(await comando.ExecuteScalarAsync());
        }

        string sqlSqlServer = $"""
            SELECT COUNT(*)
            FROM sys.tables
            WHERE SCHEMA_NAME(schema_id) = @esquema
              AND name IN ({CrearParametrosIn(tablas, "tabla")})
            """;
        await using SqlConnection conexionSqlServer = new(cadenaConexion);
        await conexionSqlServer.OpenAsync();
        await using SqlCommand comandoSqlServer = new(sqlSqlServer, conexionSqlServer);
        comandoSqlServer.Parameters.AddWithValue("esquema", esquema);
        AgregarParametros(comandoSqlServer, tablas, "tabla");
        return Convert.ToInt32(await comandoSqlServer.ExecuteScalarAsync());
    }

    private static async Task<int> ContarLlavesForaneasAsync(
        MotorBaseDatosMigracion motor,
        string cadenaConexion,
        string esquema,
        IReadOnlyCollection<string> nombres)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            string sql = $"""
                SELECT COUNT(*)
                FROM information_schema.table_constraints
                WHERE table_schema = @esquema
                  AND constraint_type = 'FOREIGN KEY'
                  AND constraint_name IN ({CrearParametrosIn(nombres, "nombre")})
                """;
            await using NpgsqlConnection conexion = new(cadenaConexion);
            await conexion.OpenAsync();
            await using NpgsqlCommand comando = new(sql, conexion);
            comando.Parameters.AddWithValue("esquema", esquema);
            AgregarParametros(comando, nombres, "nombre");
            return Convert.ToInt32(await comando.ExecuteScalarAsync());
        }

        string sqlSqlServer = $"""
            SELECT COUNT(*)
            FROM sys.foreign_keys fk
            INNER JOIN sys.tables t ON fk.parent_object_id = t.object_id
            WHERE SCHEMA_NAME(t.schema_id) = @esquema
              AND fk.name IN ({CrearParametrosIn(nombres, "nombre")})
            """;
        await using SqlConnection conexionSqlServer = new(cadenaConexion);
        await conexionSqlServer.OpenAsync();
        await using SqlCommand comandoSqlServer = new(sqlSqlServer, conexionSqlServer);
        comandoSqlServer.Parameters.AddWithValue("esquema", esquema);
        AgregarParametros(comandoSqlServer, nombres, "nombre");
        return Convert.ToInt32(await comandoSqlServer.ExecuteScalarAsync());
    }

    private static async Task LimpiarEsquemaAsync(
        MotorBaseDatosMigracion motor,
        string cadenaConexion,
        string esquema)
    {
        if (Environment.GetEnvironmentVariable("PER_TEST_CONSERVAR_ESQUEMAS") == "1")
        {
            return;
        }

        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            await using NpgsqlConnection conexion = new(cadenaConexion);
            await conexion.OpenAsync();
            await using NpgsqlCommand comando = new($"DROP SCHEMA IF EXISTS {esquema} CASCADE;", conexion);
            await comando.ExecuteNonQueryAsync();
            return;
        }

        const string sql = """
            DECLARE @sql nvarchar(max) = N'';

            SELECT @sql += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.'
                + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';'
            FROM sys.foreign_keys fk
            INNER JOIN sys.tables t ON fk.parent_object_id = t.object_id
            WHERE SCHEMA_NAME(t.schema_id) = @esquema;
            EXEC sp_executesql @sql;

            SET @sql = N'';
            SELECT @sql += N'DROP TABLE ' + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.'
                + QUOTENAME(t.name) + N';'
            FROM sys.tables t
            WHERE SCHEMA_NAME(t.schema_id) = @esquema;
            EXEC sp_executesql @sql;

            IF SCHEMA_ID(@esquema) IS NOT NULL
            BEGIN
                SET @sql = N'DROP SCHEMA ' + QUOTENAME(@esquema) + N';';
                EXEC sp_executesql @sql;
            END
            """;
        await using SqlConnection conexionSqlServer = new(cadenaConexion);
        await conexionSqlServer.OpenAsync();
        await using SqlCommand comandoSqlServer = new(sql, conexionSqlServer);
        comandoSqlServer.Parameters.AddWithValue("esquema", esquema);
        await comandoSqlServer.ExecuteNonQueryAsync();
    }

    private static string LeerCadenaConexion(MotorBaseDatosMigracion motor)
    {
        string variable = motor == MotorBaseDatosMigracion.PostgreSql
            ? "MENSAJERIA_COMANDOS_CONEXION_POSTGRESQL"
            : "MENSAJERIA_COMANDOS_CONEXION_SQLSERVER";
        string? cadena = Environment.GetEnvironmentVariable(variable);

        Assert.False(
            string.IsNullOrWhiteSpace(cadena),
            $"La variable de entorno {variable} es obligatoria para validar las migraciones.");

        return cadena!;
    }

    private static bool SqlServerDisponible()
    {
        string? cadena = Environment.GetEnvironmentVariable("MENSAJERIA_COMANDOS_CONEXION_SQLSERVER");

        if (string.IsNullOrWhiteSpace(cadena))
        {
            return false;
        }

        try
        {
            SqlConnectionStringBuilder constructor = new(cadena)
            {
                ConnectTimeout = 3
            };
            using SqlConnection conexion = new(constructor.ConnectionString);
            conexion.Open();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string EsquemaPorDefecto(MotorBaseDatosMigracion motor)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql ? "public" : "dbo";
    }

    private static string CrearParametrosIn(IReadOnlyCollection<string> valores, string prefijo)
    {
        return string.Join(
            ", ",
            Enumerable.Range(0, valores.Count).Select(indice => $"@{prefijo}{indice}"));
    }

    private static void AgregarParametros(
        System.Data.Common.DbCommand comando,
        IReadOnlyCollection<string> valores,
        string prefijo)
    {
        int indice = 0;
        foreach (string valor in valores)
        {
            System.Data.Common.DbParameter parametro = comando.CreateParameter();
            parametro.ParameterName = $"@{prefijo}{indice}";
            parametro.Value = valor;
            comando.Parameters.Add(parametro);
            indice++;
        }
    }
}
