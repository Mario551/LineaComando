using Microsoft.Data.SqlClient;
using Npgsql;
using PER.Mensajeria.Datos.Esquema;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones.V0;

/// <summary>
/// Crea el esquema "v0" (el que creaban los inicializadores a mano) para compararlo
/// con el que generan las migraciones. Vive en el fixture porque ese SQL ya no forma
/// parte de la libreria.
/// </summary>
internal static class FixtureEsquemaV0
{
    public static async Task CrearAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        bool incluirInfobip,
        bool quitarCachedTokens)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            await new InicializadorEsquemaMensajeriaPostgresV0(cadena, esquema).InicializarAsync();
        }
        else
        {
            await new InicializadorEsquemaMensajeriaSqlServerV0(cadena, esquema).InicializarAsync();
        }

        if (incluirInfobip)
        {
            await new InicializadorModuloEsquemaInfobipV0().InicializarAsync(
                new ConfiguracionInicializacionEsquemaMensajeria
                {
                    Proveedor = motor == MotorBaseDatosMigracion.PostgreSql
                        ? ProveedorBaseDatosMensajeria.PostgreSql
                        : ProveedorBaseDatosMensajeria.SqlServer,
                    CadenaConexion = cadena,
                    Esquema = esquema
                },
                CancellationToken.None);
        }

        if (quitarCachedTokens)
        {
            await EjecutarAsync(
                motor,
                cadena,
                $"ALTER TABLE {Calificado(motor, esquema, "per_informacion_tecnica_llamadas_ia_linea_conversacion")} DROP COLUMN cached_tokens;");
        }
    }

    private static async Task EjecutarAsync(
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

    private static string Calificado(
        MotorBaseDatosMigracion motor,
        string esquema,
        string tabla)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? $"{esquema}.{tabla}"
            : $"[{esquema}].[{tabla}]";
    }
}
