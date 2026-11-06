using Comun;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba la migracion 0001 del componente Infobip: tabla de informes de entrega,
/// su clave foranea hacia los intentos de envio, el indice por mensaje y el unico por
/// (mensaje, estado).
/// </summary>
public class MigracionInfobip0001InformesEntregaTest
{
    private const string Tabla = "per_informes_entrega_infobip";
    private const string ClaveForanea = "per_fk_informes_entrega_infobip_intento";
    private const string IndiceMensaje = "per_ix_informes_entrega_infobip_message";
    private const string IndiceUnico = "per_uk_informes_entrega_infobip_message_estado";

    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigracionInfobip0001_DebeCrearTablaInformes(MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false);
            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Infobip,
                "0000_Inicial");

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Infobip,
                "0001_InformesEntrega");

            Assert.True(
                await TablaExisteAsync(motor, cadena, esquema),
                $"No se creo la tabla {Tabla}.");
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    """
                    SELECT COUNT(*)
                    FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS
                    WHERE CONSTRAINT_SCHEMA = @esquema
                      AND TABLE_NAME = @tabla
                      AND CONSTRAINT_NAME = @clave
                      AND CONSTRAINT_TYPE = 'FOREIGN KEY'
                    """,
                    ("esquema", esquema),
                    ("tabla", Tabla),
                    ("clave", ClaveForanea)));
            Assert.Equal(
                1,
                await ContarIndiceAsync(motor, cadena, esquema, IndiceMensaje, unico: false));
            Assert.Equal(
                1,
                await ContarIndiceAsync(motor, cadena, esquema, IndiceUnico, unico: true));

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Infobip,
                "0000_Inicial");

            Assert.False(
                await TablaExisteAsync(motor, cadena, esquema),
                $"La tabla {Tabla} deberia haberse eliminado al aplicar Down.");
        });
    }

    private static async Task<bool> TablaExisteAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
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
            ("tabla", Tabla));
        return resultado != 0;
    }

    private static Task<long> ContarIndiceAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        string indice,
        bool unico)
    {
        string sql = motor == MotorBaseDatosMigracion.PostgreSql
            ? """
              SELECT COUNT(*)
              FROM pg_indexes i
              JOIN pg_class c ON c.relname = i.indexname
              JOIN pg_namespace n ON n.oid = c.relnamespace AND n.nspname = i.schemaname
              JOIN pg_index x ON x.indexrelid = c.oid
              WHERE i.schemaname = @esquema
                AND i.tablename = @tabla
                AND i.indexname = @indice
                AND x.indisunique = @unico
              """
            : """
              SELECT COUNT(*)
              FROM sys.indexes i
              JOIN sys.tables t ON t.object_id = i.object_id
              JOIN sys.schemas s ON s.schema_id = t.schema_id
              WHERE s.name = @esquema
                AND t.name = @tabla
                AND i.name = @indice
                AND i.is_unique = @unico
              """;

        return AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            sql,
            ("esquema", esquema),
            ("tabla", Tabla),
            ("indice", indice),
            ("unico", unico));
    }

    private static void SaltarSiNoDisponible(MotorBaseDatosMigracion motor)
    {
        if (motor == MotorBaseDatosMigracion.SqlServer)
        {
            Skip.If(
                !AyudasMigracionesTest.EstaDisponible(motor),
                "SQL Server no esta disponible en esta maquina.");
            return;
        }

        Assert.True(
            AyudasMigracionesTest.EstaDisponible(motor),
            "PostgreSQL no responde en esta maquina.");
    }
}
