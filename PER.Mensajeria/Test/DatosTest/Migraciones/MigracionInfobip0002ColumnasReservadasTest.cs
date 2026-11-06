using Comun;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba la migracion 0002 del componente Infobip en SQL Server: las columnas
/// "key" y "action" se renombran a "node_key" y "reaction_action" junto con las
/// restricciones de comprobacion y los filtros de indice que las referencian. El
/// retroceso a 0001 debe restaurar los nombres antiguos.
/// </summary>
public class MigracionInfobip0002ColumnasReservadasTest
{
    private const string TablaNodos = "per_flow_response_nodes_infobip";
    private const string TablaReacciones = "per_reaction_messages_infobip";
    private const string RestriccionReaccion = "per_ck_reaction_messages_action";
    private const string RestriccionKeyOrIndex = "per_ck_flow_response_nodes_key_or_index";
    private const string RestriccionRootKey = "per_ck_flow_response_nodes_root_key";
    private const string IndiceRootKey = "per_uk_flow_response_nodes_root_key";
    private const string IndiceSiblingKey = "per_uk_flow_response_nodes_sibling_key";

    [SkippableFact]
    public async Task MigracionInfobip0002_DebeRenombrarColumnasReservadasEnSqlServer()
    {
        SaltarSiNoDisponible();
        string cadena = AyudasMigracionesTest.CadenaConexion(MotorBaseDatosMigracion.SqlServer);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(
            MotorBaseDatosMigracion.SqlServer,
            esquema,
            async () =>
            {
                MigradorMensajeria migrador = new();
                await migrador.MigrarAsync(
                    MotorBaseDatosMigracion.SqlServer,
                    cadena,
                    esquema,
                    incluirInfobip: false);
                await migrador.MigrarHastaAsync(
                    MotorBaseDatosMigracion.SqlServer,
                    cadena,
                    esquema,
                    ComponenteMigracion.Infobip,
                    "0000_Inicial");
                await migrador.MigrarHastaAsync(
                    MotorBaseDatosMigracion.SqlServer,
                    cadena,
                    esquema,
                    ComponenteMigracion.Infobip,
                    "0001_InformesEntrega");

                // Antes de 0002 siguen existiendo los nombres historicos.
                Assert.Equal(1, await ContarColumnaAsync(cadena, esquema, TablaNodos, "key"));
                Assert.Equal(1, await ContarColumnaAsync(cadena, esquema, TablaReacciones, "action"));

                await migrador.MigrarHastaAsync(
                    MotorBaseDatosMigracion.SqlServer,
                    cadena,
                    esquema,
                    ComponenteMigracion.Infobip,
                    "0002_ColumnasReservadasSqlServer");

                Assert.Equal(1, await ContarColumnaAsync(cadena, esquema, TablaNodos, "node_key"));
                Assert.Equal(0, await ContarColumnaAsync(cadena, esquema, TablaNodos, "key"));
                Assert.Equal(1, await ContarColumnaAsync(cadena, esquema, TablaReacciones, "reaction_action"));
                Assert.Equal(0, await ContarColumnaAsync(cadena, esquema, TablaReacciones, "action"));

                Assert.Equal(
                    1,
                    await ContarRestriccionAsync(
                        cadena,
                        esquema,
                        TablaReacciones,
                        RestriccionReaccion,
                        "%reaction_action%",
                        "%[[]action]%"));
                Assert.Equal(
                    1,
                    await ContarRestriccionAsync(
                        cadena,
                        esquema,
                        TablaNodos,
                        RestriccionKeyOrIndex,
                        "%node_key%",
                        "%[[]key]%"));
                Assert.Equal(
                    1,
                    await ContarRestriccionAsync(
                        cadena,
                        esquema,
                        TablaNodos,
                        RestriccionRootKey,
                        "%node_key%",
                        "%[[]key]%"));

                Assert.Equal(
                    1,
                    await ContarIndiceAsync(cadena, esquema, IndiceRootKey, "%node_key%", "%[[]key]%"));
                Assert.Equal(
                    1,
                    await ContarIndiceAsync(cadena, esquema, IndiceSiblingKey, "%node_key%", "%[[]key]%"));

                // Down: los nombres antiguos vuelven, con las restricciones e indices que
                // SQL Server necesita delimitados para aceptar las palabras reservadas.
                await migrador.MigrarHastaAsync(
                    MotorBaseDatosMigracion.SqlServer,
                    cadena,
                    esquema,
                    ComponenteMigracion.Infobip,
                    "0001_InformesEntrega");

                Assert.Equal(1, await ContarColumnaAsync(cadena, esquema, TablaNodos, "key"));
                Assert.Equal(0, await ContarColumnaAsync(cadena, esquema, TablaNodos, "node_key"));
                Assert.Equal(1, await ContarColumnaAsync(cadena, esquema, TablaReacciones, "action"));
                Assert.Equal(0, await ContarColumnaAsync(cadena, esquema, TablaReacciones, "reaction_action"));

                Assert.Equal(
                    1,
                    await ContarRestriccionAsync(
                        cadena,
                        esquema,
                        TablaReacciones,
                        RestriccionReaccion,
                        "%[[]action]%",
                        null));
                Assert.Equal(
                    1,
                    await ContarRestriccionAsync(
                        cadena,
                        esquema,
                        TablaNodos,
                        RestriccionKeyOrIndex,
                        "%[[]key]%",
                        null));
                Assert.Equal(
                    1,
                    await ContarRestriccionAsync(
                        cadena,
                        esquema,
                        TablaNodos,
                        RestriccionRootKey,
                        "%[[]key]%",
                        null));

                Assert.Equal(
                    1,
                    await ContarIndiceAsync(cadena, esquema, IndiceRootKey, "%[[]key]%", null));
                Assert.Equal(
                    1,
                    await ContarIndiceAsync(cadena, esquema, IndiceSiblingKey, "%[[]key]%", null));
            });
    }

    private static Task<long> ContarColumnaAsync(
        string cadena,
        string esquema,
        string tabla,
        string columna)
    {
        return AyudasMigracionesTest.EscalarAsync(
            MotorBaseDatosMigracion.SqlServer,
            cadena,
            """
            SELECT COUNT(*)
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @esquema
              AND TABLE_NAME = @tabla
              AND COLUMN_NAME = @columna
            """,
            ("esquema", esquema),
            ("tabla", tabla),
            ("columna", columna));
    }

    private static Task<long> ContarRestriccionAsync(
        string cadena,
        string esquema,
        string tabla,
        string nombre,
        string fragmento,
        string? fragmentoProhibido)
    {
        string filtroProhibido = fragmentoProhibido is null
            ? string.Empty
            : " AND cc.definition NOT LIKE @fragmentoProhibido";
        string sql = $"""
            SELECT COUNT(*)
            FROM sys.check_constraints cc
            INNER JOIN sys.tables t ON t.object_id = cc.parent_object_id
            INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
            WHERE s.name = @esquema
              AND t.name = @tabla
              AND cc.name = @nombre
              AND cc.definition LIKE @fragmento{filtroProhibido}
            """;

        if (fragmentoProhibido is null)
        {
            return AyudasMigracionesTest.EscalarAsync(
                MotorBaseDatosMigracion.SqlServer,
                cadena,
                sql,
                ("esquema", esquema),
                ("tabla", tabla),
                ("nombre", nombre),
                ("fragmento", fragmento));
        }

        return AyudasMigracionesTest.EscalarAsync(
            MotorBaseDatosMigracion.SqlServer,
            cadena,
            sql,
            ("esquema", esquema),
            ("tabla", tabla),
            ("nombre", nombre),
            ("fragmento", fragmento),
            ("fragmentoProhibido", fragmentoProhibido));
    }

    private static Task<long> ContarIndiceAsync(
        string cadena,
        string esquema,
        string nombre,
        string fragmento,
        string? fragmentoProhibido)
    {
        string filtroProhibido = fragmentoProhibido is null
            ? string.Empty
            : " AND i.filter_definition NOT LIKE @fragmentoProhibido";
        string sql = $"""
            SELECT COUNT(*)
            FROM sys.indexes i
            INNER JOIN sys.tables t ON t.object_id = i.object_id
            INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
            WHERE s.name = @esquema
              AND t.name = @tabla
              AND i.name = @nombre
              AND i.is_unique = 1
              AND i.filter_definition LIKE @fragmento{filtroProhibido}
            """;

        if (fragmentoProhibido is null)
        {
            return AyudasMigracionesTest.EscalarAsync(
                MotorBaseDatosMigracion.SqlServer,
                cadena,
                sql,
                ("esquema", esquema),
                ("tabla", TablaNodos),
                ("nombre", nombre),
                ("fragmento", fragmento));
        }

        return AyudasMigracionesTest.EscalarAsync(
            MotorBaseDatosMigracion.SqlServer,
            cadena,
            sql,
            ("esquema", esquema),
            ("tabla", TablaNodos),
            ("nombre", nombre),
            ("fragmento", fragmento),
            ("fragmentoProhibido", fragmentoProhibido));
    }

    private static void SaltarSiNoDisponible()
    {
        Skip.If(
            !AyudasMigracionesTest.EstaDisponible(MotorBaseDatosMigracion.SqlServer),
            "SQL Server no esta disponible en esta maquina.");
    }
}
