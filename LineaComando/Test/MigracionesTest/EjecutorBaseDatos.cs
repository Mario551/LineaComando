using System.Data.Common;
using Microsoft.Data.SqlClient;
using Npgsql;
using PER.Comandos.LineaComandos.Migraciones;

namespace MigracionesTest;

/// <summary>
/// Acceso mínimo a la base de datos para preparar y comprobar los esquemas de prueba.
/// </summary>
internal static class EjecutorBaseDatos
{
    public static async Task EjecutarAsync(
        MotorBaseDatosLineaComando motor,
        string cadenaConexion,
        string sql,
        CancellationToken ct = default)
    {
        await using var conexion = await AbrirAsync(motor, cadenaConexion, ct);
        await using var comando = CrearComando(conexion, sql);
        await comando.ExecuteNonQueryAsync(ct);
    }

    public static async Task<object?> EscalarAsync(
        MotorBaseDatosLineaComando motor,
        string cadenaConexion,
        string sql,
        CancellationToken ct = default)
    {
        await using var conexion = await AbrirAsync(motor, cadenaConexion, ct);
        await using var comando = CrearComando(conexion, sql);
        var valor = await comando.ExecuteScalarAsync(ct);
        return valor is DBNull ? null : valor;
    }

    public static async Task<List<string?[]>> ConsultarAsync(
        MotorBaseDatosLineaComando motor,
        string cadenaConexion,
        string sql,
        CancellationToken ct = default)
    {
        await using var conexion = await AbrirAsync(motor, cadenaConexion, ct);
        await using var comando = CrearComando(conexion, sql);
        await using var lector = await comando.ExecuteReaderAsync(ct);

        var filas = new List<string?[]>();

        while (await lector.ReadAsync(ct))
        {
            var valores = new string?[lector.FieldCount];

            for (int i = 0; i < lector.FieldCount; i++)
            {
                var valor = lector.GetValue(i);
                valores[i] = valor is DBNull
                    ? null
                    : Convert.ToString(valor, System.Globalization.CultureInfo.InvariantCulture);
            }

            filas.Add(valores);
        }

        return filas;
    }

    public static async Task<List<string>> ConsultarTextoAsync(
        MotorBaseDatosLineaComando motor,
        string cadenaConexion,
        string sql,
        CancellationToken ct = default)
    {
        var filas = await ConsultarAsync(motor, cadenaConexion, sql, ct);
        return filas.Select(fila => fila[0] ?? string.Empty).ToList();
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
        var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        return comando;
    }
}
