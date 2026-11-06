using Microsoft.Data.SqlClient;
using Npgsql;
using PER.Comandos.LineaComandos.Migraciones;

namespace MigracionesTest;

/// <summary>
/// Cadenas de conexión y comprobación de disponibilidad de los motores usados en las pruebas.
/// </summary>
internal static class ConexionPruebas
{
    public const string VariablePostgreSql = "LINEA_COMANDOS_CONEXION_POSTGRESQL";
    public const string VariableSqlServer = "LINEA_COMANDOS_CONEXION_SQLSERVER";

    public static string Obtener(MotorBaseDatosLineaComando motor)
    {
        var variable = motor == MotorBaseDatosLineaComando.PostgreSql
            ? VariablePostgreSql
            : VariableSqlServer;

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

    /// <summary>
    /// Comprueba que el motor responde. Si SQL Server no está disponible, la prueba se
    /// marca como omitida con el error de conexión (PostgreSQL nunca se omite).
    /// </summary>
    public static async Task ComprobarDisponibleAsync(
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
