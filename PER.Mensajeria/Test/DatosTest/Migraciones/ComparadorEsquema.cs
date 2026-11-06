using System.Data.Common;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Npgsql;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Compara el esquema creado por las migraciones con el que crean los inicializadores
/// actuales ("v0"). Se comparan tablas, columnas, PK, FK, indices y filas de catalogo.
/// La tabla de historial de migraciones se excluye.
/// </summary>
internal static class ComparadorEsquema
{
    public static async Task CompararAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquemaV0,
        string esquemaMigrado)
    {
        AssertIguales(
            "tablas",
            await ObtenerTablasAsync(motor, cadena, esquemaV0),
            await ObtenerTablasAsync(motor, cadena, esquemaMigrado));

        AssertIguales(
            "columnas",
            await ObtenerColumnasAsync(motor, cadena, esquemaV0),
            await ObtenerColumnasAsync(motor, cadena, esquemaMigrado));

        AssertIguales(
            "claves primarias",
            await ObtenerClavesPrimariasAsync(motor, cadena, esquemaV0),
            await ObtenerClavesPrimariasAsync(motor, cadena, esquemaMigrado));

        AssertIguales(
            "indices",
            await ObtenerIndicesAsync(motor, cadena, esquemaV0),
            await ObtenerIndicesAsync(motor, cadena, esquemaMigrado));

        AssertIguales(
            "llaves foraneas",
            await ObtenerLlavesForaneasAsync(motor, cadena, esquemaV0),
            await ObtenerLlavesForaneasAsync(motor, cadena, esquemaMigrado));

        AssertIguales(
            "filas",
            await ObtenerFilasAsync(motor, cadena, esquemaV0),
            await ObtenerFilasAsync(motor, cadena, esquemaMigrado));
    }

    private static Task<List<string>> ObtenerTablasAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        const string sqlComun = """
            SELECT TABLE_NAME
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_SCHEMA = @esquema
              AND TABLE_TYPE = 'BASE TABLE'
              AND TABLE_NAME NOT LIKE 'per_migraciones_%'
            ORDER BY TABLE_NAME
            """;
        return ConsultarValoresAsync(motor, cadena, sqlComun, esquema);
    }

    private static async Task<List<string>> ObtenerColumnasAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        string sql = motor == MotorBaseDatosMigracion.PostgreSql
            ? """
              SELECT c.table_name,
                     c.column_name,
                     c.data_type,
                     c.is_nullable,
                     c.character_maximum_length,
                     c.column_default,
                     c.is_identity
              FROM information_schema.columns c
              INNER JOIN information_schema.tables t
                  ON t.table_schema = c.table_schema
                 AND t.table_name = c.table_name
                 AND t.table_type = 'BASE TABLE'
              WHERE c.table_schema = @esquema
                AND c.table_name NOT LIKE 'per_migraciones_%'
              ORDER BY c.table_name, c.column_name
              """
            : """
              SELECT c.TABLE_NAME,
                     c.COLUMN_NAME,
                     c.DATA_TYPE,
                     c.IS_NULLABLE,
                     c.CHARACTER_MAXIMUM_LENGTH,
                     c.COLUMN_DEFAULT,
                     COLUMNPROPERTY(
                         OBJECT_ID(QUOTENAME(c.TABLE_SCHEMA) + '.' + QUOTENAME(c.TABLE_NAME)),
                         c.COLUMN_NAME,
                         'IsIdentity') AS IS_IDENTITY
              FROM INFORMATION_SCHEMA.COLUMNS c
              INNER JOIN INFORMATION_SCHEMA.TABLES t
                  ON t.TABLE_SCHEMA = c.TABLE_SCHEMA
                 AND t.TABLE_NAME = c.TABLE_NAME
                 AND t.TABLE_TYPE = 'BASE TABLE'
              WHERE c.TABLE_SCHEMA = @esquema
                AND c.TABLE_NAME NOT LIKE 'per_migraciones_%'
              ORDER BY c.TABLE_NAME, c.COLUMN_NAME
              """;

        List<string?[]> filas = await ConsultarAsync(motor, cadena, sql, esquema);
        return filas.Select(fila =>
        {
            string longitud = fila[4] is null
                ? "-"
                : Convert.ToString(fila[4], CultureInfo.InvariantCulture)!;
            string valorPorDefecto = NormalizarValorPorDefecto(
                Convert.ToString(fila[5], CultureInfo.InvariantCulture),
                Convert.ToString(fila[6], CultureInfo.InvariantCulture));
            return $"{fila[0]}.{fila[1]}|tipo={fila[2]}|nulo={fila[3]}|longitud={longitud}|defecto={valorPorDefecto}";
        }).ToList();
    }

    private static string NormalizarValorPorDefecto(string? valorPorDefecto, string? esIdentidad)
    {
        // SERIAL crea una secuencia con nextval; las migraciones usan columnas IDENTITY.
        // Ambas formas generan valores automaticos y se consideran equivalentes.
        if (string.Equals(esIdentidad, "YES", StringComparison.OrdinalIgnoreCase)
            || esIdentidad == "1"
            || valorPorDefecto?.StartsWith("nextval(", StringComparison.OrdinalIgnoreCase) == true)
        {
            return "<identidad>";
        }

        return valorPorDefecto ?? "";
    }

    private static async Task<List<string>> ObtenerClavesPrimariasAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        // No se compara el nombre de la restriccion: PostgreSQL lo autogenera como
        // <tabla>_pkey para el SQL v0 y EF lo nombra PK_<tabla> en las migraciones.
        string sql = motor == MotorBaseDatosMigracion.PostgreSql
            ? """
              SELECT t.relname AS tabla,
                     string_agg(a.attname, ',' ORDER BY k.ordinality) AS columnas
              FROM pg_index i
              INNER JOIN pg_class t ON t.oid = i.indrelid
              INNER JOIN pg_namespace n ON n.oid = t.relnamespace
              CROSS JOIN LATERAL unnest(i.indkey) WITH ORDINALITY AS k(attnum, ordinality)
              INNER JOIN pg_attribute a
                  ON a.attrelid = t.oid
                 AND a.attnum = k.attnum
              WHERE n.nspname = @esquema
                AND i.indisprimary
                AND t.relname NOT LIKE 'per_migraciones_%'
              GROUP BY t.relname
              ORDER BY t.relname
              """
            : """
              SELECT t.name AS tabla,
                     STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal) AS columnas
              FROM sys.indexes i
              INNER JOIN sys.tables t ON t.object_id = i.object_id
              INNER JOIN sys.index_columns ic
                  ON ic.object_id = i.object_id
                 AND ic.index_id = i.index_id
                 AND ic.is_included_column = 0
              INNER JOIN sys.columns c
                  ON c.object_id = ic.object_id
                 AND c.column_id = ic.column_id
              WHERE SCHEMA_NAME(t.schema_id) = @esquema
                AND i.is_primary_key = 1
                AND t.name NOT LIKE 'per_migraciones_%'
              GROUP BY t.name
              ORDER BY t.name
              """;

        List<string?[]> filas = await ConsultarAsync(motor, cadena, sql, esquema);
        return filas.Select(fila => $"{fila[0]}|columnas={fila[1]}").ToList();
    }

    private static async Task<List<string>> ObtenerIndicesAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        string sql = motor == MotorBaseDatosMigracion.PostgreSql
            ? """
              SELECT t.relname AS tabla,
                     ic.relname AS indice,
                     i.indisunique AS unico,
                     pg_get_expr(i.indpred, i.indrelid) AS filtro,
                     string_agg(a.attname, ',' ORDER BY k.ordinality) AS columnas
              FROM pg_index i
              INNER JOIN pg_class t ON t.oid = i.indrelid
              INNER JOIN pg_namespace n ON n.oid = t.relnamespace
              INNER JOIN pg_class ic ON ic.oid = i.indexrelid
              CROSS JOIN LATERAL unnest(i.indkey) WITH ORDINALITY AS k(attnum, ordinality)
              INNER JOIN pg_attribute a
                  ON a.attrelid = t.oid
                 AND a.attnum = k.attnum
              WHERE n.nspname = @esquema
                AND NOT i.indisprimary
                AND t.relname NOT LIKE 'per_migraciones_%'
              GROUP BY t.relname, ic.relname, i.indisunique, pg_get_expr(i.indpred, i.indrelid)
              ORDER BY t.relname, ic.relname
              """
            : """
              SELECT t.name AS tabla,
                     i.name AS indice,
                     CAST(i.is_unique AS int) AS unico,
                     ISNULL(i.filter_definition, '') AS filtro,
                     STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal) AS columnas
              FROM sys.indexes i
              INNER JOIN sys.tables t ON t.object_id = i.object_id
              INNER JOIN sys.index_columns ic
                  ON ic.object_id = i.object_id
                 AND ic.index_id = i.index_id
                 AND ic.is_included_column = 0
              INNER JOIN sys.columns c
                  ON c.object_id = ic.object_id
                 AND c.column_id = ic.column_id
              WHERE SCHEMA_NAME(t.schema_id) = @esquema
                AND i.is_primary_key = 0
                AND i.is_hypothetical = 0
                AND i.name IS NOT NULL
                AND t.name NOT LIKE 'per_migraciones_%'
              GROUP BY t.name, i.name, i.is_unique, i.filter_definition
              ORDER BY t.name, i.name
              """;

        List<string?[]> filas = await ConsultarAsync(motor, cadena, sql, esquema);
        return filas.Select(fila =>
        {
            string valorUnico = Convert.ToString(fila[2], CultureInfo.InvariantCulture) ?? "";
            bool unico = valorUnico == "1"
                || valorUnico.Equals("true", StringComparison.OrdinalIgnoreCase);
            string filtro = Convert.ToString(fila[3], CultureInfo.InvariantCulture) ?? "";
            return $"{fila[0]}|{fila[1]}|unico={unico}|filtro={filtro}|columnas={fila[4]}";
        }).ToList();
    }

    private static async Task<List<string>> ObtenerLlavesForaneasAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        string sql = motor == MotorBaseDatosMigracion.PostgreSql
            ? """
              SELECT t.relname AS tabla,
                     c.conname AS nombre,
                     (
                         SELECT string_agg(a.attname, ',' ORDER BY k.ordinality)
                         FROM unnest(c.conkey) WITH ORDINALITY AS k(attnum, ordinality)
                         INNER JOIN pg_attribute a
                             ON a.attrelid = t.oid
                            AND a.attnum = k.attnum
                     ) AS columnas,
                     pt.relname AS tabla_destino,
                     (
                         SELECT string_agg(a.attname, ',' ORDER BY k.ordinality)
                         FROM unnest(c.confkey) WITH ORDINALITY AS k(attnum, ordinality)
                         INNER JOIN pg_attribute a
                             ON a.attrelid = pt.oid
                            AND a.attnum = k.attnum
                     ) AS columnas_destino,
                     c.confdeltype::text AS accion
              FROM pg_constraint c
              INNER JOIN pg_class t ON t.oid = c.conrelid
              INNER JOIN pg_namespace n ON n.oid = t.relnamespace
              INNER JOIN pg_class pt ON pt.oid = c.confrelid
              WHERE n.nspname = @esquema
                AND c.contype = 'f'
                AND t.relname NOT LIKE 'per_migraciones_%'
              ORDER BY t.relname, c.conname
              """
            : """
              SELECT tp.name AS tabla,
                     fk.name AS nombre,
                     STRING_AGG(cp.name, ',') WITHIN GROUP (ORDER BY fkc.constraint_column_id) AS columnas,
                     tr.name AS tabla_destino,
                     STRING_AGG(cr.name, ',') WITHIN GROUP (ORDER BY fkc.constraint_column_id) AS columnas_destino,
                     fk.delete_referential_action_desc AS accion
              FROM sys.foreign_keys fk
              INNER JOIN sys.tables tp ON tp.object_id = fk.parent_object_id
              INNER JOIN sys.tables tr ON tr.object_id = fk.referenced_object_id
              INNER JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
              INNER JOIN sys.columns cp
                  ON cp.object_id = fkc.parent_object_id
                 AND cp.column_id = fkc.parent_column_id
              INNER JOIN sys.columns cr
                  ON cr.object_id = fkc.referenced_object_id
                 AND cr.column_id = fkc.referenced_column_id
              WHERE SCHEMA_NAME(tp.schema_id) = @esquema
                AND tp.name NOT LIKE 'per_migraciones_%'
              GROUP BY tp.name, fk.name, tr.name, fk.delete_referential_action_desc
              ORDER BY tp.name, fk.name
              """;

        List<string?[]> filas = await ConsultarAsync(motor, cadena, sql, esquema);
        return filas.Select(fila =>
        {
            string accion = NormalizarAccion(Convert.ToString(fila[5], CultureInfo.InvariantCulture));
            return $"{fila[0]}|{fila[1]}|columnas={fila[2]}|destino={fila[3]}|columnas_destino={fila[4]}|accion={accion}";
        }).ToList();
    }

    private static string NormalizarAccion(string? accion)
    {
        return accion switch
        {
            "r" or "RESTRICT" => "RESTRICT",
            "a" or "NO_ACTION" or "NO ACTION" => "NO ACTION",
            "c" or "CASCADE" => "CASCADE",
            "n" or "SET_NULL" or "SET NULL" => "SET NULL",
            "d" or "SET_DEFAULT" or "SET DEFAULT" => "SET DEFAULT",
            _ => accion ?? ""
        };
    }

    private static async Task<List<string>> ObtenerFilasAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        List<string> tablas = await ObtenerTablasAsync(motor, cadena, esquema);
        List<string> filas = [];

        await using DbConnection conexion = AbrirConexion(motor, cadena);
        await conexion.OpenAsync();

        foreach (string tabla in tablas)
        {
            await using DbCommand comando = conexion.CreateCommand();
            comando.CommandText =
                $"SELECT * FROM {Delimitar(motor, esquema)}.{Delimitar(motor, tabla)} ORDER BY 1";
            await using DbDataReader lector = await comando.ExecuteReaderAsync();
            List<string> nombres = Enumerable
                .Range(0, lector.FieldCount)
                .Select(lector.GetName)
                .ToList();
            int numeroFila = 0;

            while (await lector.ReadAsync())
            {
                List<string> valores = [];
                for (int indice = 0; indice < lector.FieldCount; indice++)
                {
                    valores.Add(
                        $"{nombres[indice]}={(lector.IsDBNull(indice) ? "<null>" : Convert.ToString(lector.GetValue(indice), CultureInfo.InvariantCulture))}");
                }

                filas.Add($"{tabla}#{numeroFila}|{string.Join(";", valores)}");
                numeroFila++;
            }
        }

        return filas;
    }

    private static async Task<List<string>> ConsultarValoresAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string sql,
        string esquema)
    {
        List<string?[]> filas = await ConsultarAsync(motor, cadena, sql, esquema);
        return filas
            .Select(fila => Convert.ToString(fila[0], CultureInfo.InvariantCulture) ?? "")
            .ToList();
    }

    private static async Task<List<string?[]>> ConsultarAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string sql,
        string esquema)
    {
        await using DbConnection conexion = AbrirConexion(motor, cadena);
        await conexion.OpenAsync();

        for (int intento = 1; ; intento++)
        {
            try
            {
                await using DbCommand comando = conexion.CreateCommand();
                comando.CommandText = sql;
                DbParameter parametro = comando.CreateParameter();
                parametro.ParameterName = "@esquema";
                parametro.Value = esquema;
                comando.Parameters.Add(parametro);

                List<string?[]> filas = [];
                await using DbDataReader lector = await comando.ExecuteReaderAsync();
                while (await lector.ReadAsync())
                {
                    string?[] valores = new string?[lector.FieldCount];
                    for (int indice = 0; indice < lector.FieldCount; indice++)
                    {
                        valores[indice] = lector.IsDBNull(indice)
                            ? null
                            : Convert.ToString(lector.GetValue(indice), CultureInfo.InvariantCulture);
                    }

                    filas.Add(valores);
                }

                return filas;
            }
            catch (SqlException ex) when (ex.Number == 1205 && intento < 8)
            {
                // Otra prueba puede estar creando o borrando su esquema al mismo tiempo.
                await Task.Delay(TimeSpan.FromMilliseconds(100 * intento));
            }
        }
    }

    private static DbConnection AbrirConexion(MotorBaseDatosMigracion motor, string cadena)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? new NpgsqlConnection(cadena)
            : new SqlConnection(cadena);
    }

    private static string Delimitar(MotorBaseDatosMigracion motor, string identificador)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? $"\"{identificador}\""
            : $"[{identificador}]";
    }

    private static void AssertIguales(string aspecto, List<string> esperado, List<string> actual)
    {
        if (esperado.SequenceEqual(actual))
        {
            return;
        }

        List<string> soloEsperado = esperado.Except(actual).ToList();
        List<string> soloActual = actual.Except(esperado).ToList();
        Assert.Fail(
            $"Diferencia en {aspecto}.\n" +
            $"Solo en el esquema v0 ({soloEsperado.Count}):\n{string.Join("\n", soloEsperado.Take(15))}\n" +
            $"Solo en el esquema migrado ({soloActual.Count}):\n{string.Join("\n", soloActual.Take(15))}");
    }
}
