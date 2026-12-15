using System.Data.Common;
using Comun;
using Microsoft.Data.SqlClient;
using Npgsql;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba la migracion 0009: creacion y eliminacion de la tabla normalizada
/// <c>per_elementos_multimedia_contexto</c> en PostgreSQL y SQL Server.
/// </summary>
public class Migracion0009ElementosMultimediaContextoTest
{
    private const string Migracion0008 = "0008_VentanaWhatsApp";
    private const string Migracion0009 = "0009_ElementosMultimediaContexto";
    private const string TablaElementosMultimedia = "per_elementos_multimedia_contexto";

    private static readonly string[] ColumnasEsperadas =
    [
        "clave",
        "extension",
        "id",
        "id_metadata_entrada_contexto_ia",
        "identificador",
        "mime",
        "nombre_archivo",
        "orden",
        "pie",
        "proveedor",
        "tamano_bytes",
        "tipo_mensaje",
        "vigente_hasta"
    ];

    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [Theory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0009_DebeCrearYEliminarTablaElementosMultimediaContexto(
        MotorBaseDatosMigracion motor)
    {
        Assert.True(
            AyudasMigracionesTest.EstaDisponible(motor),
            $"El motor {motor} debe estar disponible.");

        MigradorMensajeria migrador = new();
        IReadOnlyList<string> migraciones = migrador.ObtenerMigraciones(
            motor,
            ComponenteMigracion.Mensajeria);
        Assert.Contains(
            migraciones,
            migracion => string.Equals(migracion, Migracion0009, StringComparison.Ordinal)
                || migracion.EndsWith("_" + Migracion0009, StringComparison.Ordinal));

        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            await MigracionesPrueba.ConMigracionSqlServerAsync(
                motor,
                () => migrador.MigrarHastaAsync(
                    motor,
                    cadena,
                    esquema,
                    ComponenteMigracion.Mensajeria,
                    Migracion0008));

            Assert.False(
                await TablaExisteAsync(motor, cadena, esquema, TablaElementosMultimedia),
                $"La tabla {TablaElementosMultimedia} no debe existir en {Migracion0008}.");

            await MigracionesPrueba.ConMigracionSqlServerAsync(
                motor,
                () => migrador.MigrarHastaAsync(
                    motor,
                    cadena,
                    esquema,
                    ComponenteMigracion.Mensajeria,
                    Migracion0009));

            Assert.True(
                await TablaExisteAsync(motor, cadena, esquema, TablaElementosMultimedia),
                $"La tabla {TablaElementosMultimedia} debe existir despues de aplicar {Migracion0009}.");

            List<string> columnas = await LeerColumnasAsync(
                motor,
                cadena,
                esquema,
                TablaElementosMultimedia);
            Assert.Equal(
                ColumnasEsperadas.OrderBy(columna => columna, StringComparer.Ordinal).ToArray(),
                columnas.OrderBy(columna => columna, StringComparer.Ordinal).ToArray());

            await MigracionesPrueba.ConMigracionSqlServerAsync(
                motor,
                () => migrador.MigrarHastaAsync(
                    motor,
                    cadena,
                    esquema,
                    ComponenteMigracion.Mensajeria,
                    Migracion0008));

            Assert.False(
                await TablaExisteAsync(motor, cadena, esquema, TablaElementosMultimedia),
                $"La tabla {TablaElementosMultimedia} debe eliminarse al bajar de {Migracion0009} a {Migracion0008}.");
        });
    }

    private static async Task<bool> TablaExisteAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        string tabla)
    {
        long resultado = await AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            """
            SELECT COUNT(*)
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_SCHEMA = @esquema
              AND TABLE_NAME = @tabla
            """,
            ("esquema", esquema),
            ("tabla", tabla));
        return resultado != 0;
    }

    private static async Task<List<string>> LeerColumnasAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        string tabla)
    {
        await using DbConnection conexion = motor == MotorBaseDatosMigracion.PostgreSql
            ? new NpgsqlConnection(cadena)
            : new SqlConnection(cadena);
        await conexion.OpenAsync();
        await using DbCommand comando = conexion.CreateCommand();
        comando.CommandText = """
            SELECT COLUMN_NAME
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @esquema
              AND TABLE_NAME = @tabla
            """;

        DbParameter parametroEsquema = comando.CreateParameter();
        parametroEsquema.ParameterName = "@esquema";
        parametroEsquema.Value = esquema;
        comando.Parameters.Add(parametroEsquema);

        DbParameter parametroTabla = comando.CreateParameter();
        parametroTabla.ParameterName = "@tabla";
        parametroTabla.Value = tabla;
        comando.Parameters.Add(parametroTabla);

        List<string> columnas = [];
        await using DbDataReader lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            columnas.Add(lector.GetString(0));
        }

        return columnas;
    }
}
