using System.Text.RegularExpressions;
using PER.Comandos.LineaComandos.Migraciones;

namespace MigracionesTest;

/// <summary>
/// Lee los objetos de un esquema (tablas, columnas, índices, FK, funciones y
/// procedimientos) en forma de líneas canónicas comparables entre dos esquemas.
/// </summary>
internal static class ComparadorEsquemas
{
    private const string TablaHistorial = MigradorLineaComando.TablaHistorial;

    public static Task<List<string>> LeerAsync(EntornoPrueba entorno)
    {
        return entorno.Motor == MotorBaseDatosLineaComando.PostgreSql
            ? LeerPostgreSqlAsync(entorno)
            : LeerSqlServerAsync(entorno);
    }

    private static async Task<List<string>> LeerPostgreSqlAsync(EntornoPrueba entorno)
    {
        var esquema = entorno.Esquema;
        var objetos = new List<string>();

        var tablas = await entorno.ConsultarTextoAsync($@"
SELECT table_name
FROM information_schema.tables
WHERE table_schema = '{esquema}'
  AND table_type = 'BASE TABLE'
  AND table_name <> '{TablaHistorial}'
ORDER BY table_name;");

        objetos.AddRange(tablas.Select(tabla => $"tabla:{tabla}"));

        var columnas = await entorno.ConsultarTextoAsync($@"
SELECT table_name || '|' || column_name || '|' || data_type || '|' || udt_name || '|' ||
       is_nullable || '|' || coalesce(character_maximum_length::text, '-') || '|' ||
       coalesce(numeric_precision::text, '-') || '|' || coalesce(numeric_scale::text, '-')
FROM information_schema.columns
WHERE table_schema = '{esquema}'
  AND table_name <> '{TablaHistorial}'
ORDER BY table_name, ordinal_position;");

        objetos.AddRange(columnas.Select(columna => $"columna:{columna}"));

        var indices = await entorno.ConsultarTextoAsync($@"
SELECT tablename || '|' || indexname || '|' || replace(indexdef, '{esquema}', '<esquema>')
FROM pg_indexes
WHERE schemaname = '{esquema}'
  AND tablename <> '{TablaHistorial}'
ORDER BY tablename, indexname;");

        objetos.AddRange(indices.Select(indice => $"indice:{indice}"));

        var clavesForaneas = await entorno.ConsultarTextoAsync($@"
SELECT c.conname || '|' || replace(pg_get_constraintdef(c.oid), '{esquema}', '<esquema>')
FROM pg_constraint c
JOIN pg_class t ON t.oid = c.conrelid
JOIN pg_namespace n ON n.oid = t.relnamespace
WHERE n.nspname = '{esquema}'
  AND c.contype = 'f'
ORDER BY c.conname;");

        objetos.AddRange(clavesForaneas.Select(fk => $"fk:{fk}"));

        var modulos = await entorno.ConsultarTextoAsync($@"
SELECT p.proname || '|' || p.prokind::text || '|' ||
       replace(pg_get_functiondef(p.oid), '{esquema}', '<esquema>')
FROM pg_proc p
JOIN pg_namespace n ON n.oid = p.pronamespace
WHERE n.nspname = '{esquema}'
ORDER BY p.proname, p.prokind;");

        objetos.AddRange(modulos.Select(modulo => $"modulo:{Colapsar(modulo)}"));

        return objetos;
    }

    private static async Task<List<string>> LeerSqlServerAsync(EntornoPrueba entorno)
    {
        var esquema = entorno.Esquema;
        var objetos = new List<string>();

        var tablas = await entorno.ConsultarTextoAsync($@"
SELECT t.name
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE s.name = N'{esquema}'
  AND t.name <> N'{TablaHistorial}'
ORDER BY t.name;");

        objetos.AddRange(tablas.Select(tabla => $"tabla:{tabla}"));

        var columnas = await entorno.ConsultarTextoAsync($@"
SELECT t.name COLLATE DATABASE_DEFAULT + '|' +
       c.name COLLATE DATABASE_DEFAULT + '|' +
       ty.name COLLATE DATABASE_DEFAULT + '|' +
       CAST(c.max_length AS VARCHAR(20)) + '|' +
       CAST(c.precision AS VARCHAR(20)) + '|' +
       CAST(c.scale AS VARCHAR(20)) + '|' +
       CAST(c.is_nullable AS VARCHAR(5)) + '|' +
       CAST(c.is_identity AS VARCHAR(5))
FROM sys.columns c
JOIN sys.tables t ON t.object_id = c.object_id
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.types ty ON ty.user_type_id = c.user_type_id
WHERE s.name = N'{esquema}'
  AND t.name <> N'{TablaHistorial}'
ORDER BY t.name, c.column_id;");

        objetos.AddRange(columnas.Select(columna => $"columna:{columna}"));

        var indices = await entorno.ConsultarTextoAsync($@"
SELECT t.name COLLATE DATABASE_DEFAULT + '|' +
       i.name COLLATE DATABASE_DEFAULT + '|' +
       i.type_desc COLLATE DATABASE_DEFAULT + '|' +
       CAST(i.is_unique AS VARCHAR(5)) + '|' +
       CAST(i.is_primary_key AS VARCHAR(5)) + '|' +
       CAST(i.has_filter AS VARCHAR(5)) + '|' +
       ISNULL(i.filter_definition, N'') COLLATE DATABASE_DEFAULT + '|' +
       c.name COLLATE DATABASE_DEFAULT + '|' +
       CAST(ic.key_ordinal AS VARCHAR(20)) + '|' +
       CAST(ic.is_included_column AS VARCHAR(5))
FROM sys.indexes i
JOIN sys.tables t ON t.object_id = i.object_id
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE s.name = N'{esquema}'
  AND t.name <> N'{TablaHistorial}'
  AND i.name IS NOT NULL
ORDER BY t.name, i.name, ic.key_ordinal, c.name;");

        objetos.AddRange(indices.Select(indice => $"indice:{NormalizarIndiceSqlServer(indice)}"));

        var clavesForaneas = await entorno.ConsultarTextoAsync($@"
SELECT fk.name COLLATE DATABASE_DEFAULT + '|' +
       tp.name COLLATE DATABASE_DEFAULT + '|' +
       tr.name COLLATE DATABASE_DEFAULT + '|' +
       fk.delete_referential_action_desc COLLATE DATABASE_DEFAULT + '|' +
       pc.name COLLATE DATABASE_DEFAULT + '|' +
       rc.name COLLATE DATABASE_DEFAULT + '|' +
       CAST(fkc.constraint_column_id AS VARCHAR(20))
FROM sys.foreign_keys fk
JOIN sys.tables tp ON tp.object_id = fk.parent_object_id
JOIN sys.tables tr ON tr.object_id = fk.referenced_object_id
JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
JOIN sys.columns pc ON pc.object_id = fkc.parent_object_id AND pc.column_id = fkc.parent_column_id
JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
JOIN sys.schemas s ON s.schema_id = tp.schema_id
WHERE s.name = N'{esquema}'
  AND tp.name <> N'{TablaHistorial}'
ORDER BY fk.name, fkc.constraint_column_id;");

        objetos.AddRange(clavesForaneas.Select(fk => $"fk:{fk}"));

        var modulos = await entorno.ConsultarTextoAsync($@"
SELECT o.type COLLATE DATABASE_DEFAULT + '|' +
       o.name COLLATE DATABASE_DEFAULT + '|' +
       replace(replace(
           m.definition COLLATE DATABASE_DEFAULT,
           N'[{esquema}]',
           N'<esquema>'),
           N'{esquema}',
           N'<esquema>')
FROM sys.objects o
JOIN sys.schemas s ON s.schema_id = o.schema_id
JOIN sys.sql_modules m ON m.object_id = o.object_id
WHERE s.name = N'{esquema}'
  AND o.type IN ('FN', 'IF', 'TF', 'P')
ORDER BY o.name, o.type;");

        objetos.AddRange(modulos.Select(modulo => $"modulo:{Colapsar(modulo)}"));

        return objetos;
    }

    /// <summary>
    /// SQL Server genera nombres aleatorios para las restricciones sin nombre explícito;
    /// dos ejecuciones del mismo esquema no tienen por qué coincidir.
    /// </summary>
    private static string NormalizarIndiceSqlServer(string indice)
    {
        return Regex.Replace(
            indice,
            @"^(?<tabla>[^|]*)\|(?<nombre>(?:PK|UQ|FK|IX)__[^|]*)\|",
            "${tabla}|<auto>|");
    }

    /// <summary>
    /// Normaliza un módulo: colapsa espacios y unifica el entrecomillado de
    /// identificadores simples ("tabla", [tabla] y tabla son el mismo objeto).
    /// </summary>
    private static string Colapsar(string texto)
    {
        var colapsado = Regex.Replace(texto, @"\s+", " ").Trim();
        colapsado = Regex.Replace(colapsado, "\"([a-z_][a-z0-9_]*)\"", "$1");
        colapsado = Regex.Replace(colapsado, @"\[([A-Za-z_][A-Za-z0-9_]*)\]", "$1");
        return Regex.Replace(colapsado, @"\|\s+", "|");
    }
}
