using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Logica comun de la linea base. Si el esquema ya fue creado por los inicializadores
/// anteriores, se marca <c>0000_Inicial</c> como aplicada sin ejecutarla (en modo de
/// solo lectura no se escribe nada y queda pendiente); si solo existe parte del
/// esquema, se aborta con el mismo error que daban esos inicializadores.
/// </summary>
internal static class LineaBaseHistorialMigraciones
{
    private const string SufijoInicial = "_0000_Inicial";

    /// <summary>
    /// Aplicar migraciones exige un esquema destino. La generacion de migraciones no pasa
    /// por el historial (solo usa el modelo de diseno), asi que este control no afecta a
    /// <c>migrations add</c> ni a <c>migrations bundle</c>; impide que un bundle sin
    /// <c>--esquema</c> cree las tablas en el esquema por defecto del proveedor.
    /// </summary>
    public static void ExigirEsquema(DbContext contexto)
    {
        if (contexto is IContextoConEsquema { Esquema: { Length: > 0 } })
        {
            return;
        }

        throw new InvalidOperationException(
            "Falta el argumento --esquema: aplicar migraciones exige el esquema destino. "
            + "Ejecute el bundle con -- --esquema <nombre>.");
    }

    public static IReadOnlyList<HistoryRow> Completar(
        IHistoryRepository historial,
        DbContext contexto,
        IReadOnlyList<HistoryRow> aplicadas,
        bool soloLectura = false)
    {
        if (aplicadas.Count > 0 || !Preparar(contexto, out string? esquema, out IReadOnlyList<string> esperadas))
        {
            return aplicadas;
        }

        HashSet<string> existentes = ObtenerTablasExistentes(contexto, esquema!);
        List<string> faltantes = esperadas
            .Where(tabla => !existentes.Contains(tabla))
            .ToList();
        if (faltantes.Count == esperadas.Count)
        {
            return aplicadas;
        }

        if (faltantes.Count > 0)
        {
            throw CrearErrorEsquemaIncompleto(contexto, esquema!, faltantes);
        }

        if (soloLectura)
        {
            // La verificacion del arranque no debe escribir: sin historial no hay fila
            // de linea base, asi que 0000_Inicial se informa como pendiente.
            return aplicadas;
        }

        HistoryRow fila = CrearFilaInicial(contexto);
        string tablaHistorial = NombreTablaHistorial(contexto);
        if (!existentes.Contains(tablaHistorial))
        {
            historial.Create();
        }

        Ejecutar(contexto, historial.GetInsertScript(fila));
        return [fila];
    }

    public static async Task<IReadOnlyList<HistoryRow>> CompletarAsync(
        IHistoryRepository historial,
        DbContext contexto,
        IReadOnlyList<HistoryRow> aplicadas,
        bool soloLectura,
        CancellationToken cancellationToken)
    {
        if (aplicadas.Count > 0 || !Preparar(contexto, out string? esquema, out IReadOnlyList<string> esperadas))
        {
            return aplicadas;
        }

        HashSet<string> existentes = await ObtenerTablasExistentesAsync(
            contexto,
            esquema!,
            cancellationToken);
        List<string> faltantes = esperadas
            .Where(tabla => !existentes.Contains(tabla))
            .ToList();
        if (faltantes.Count == esperadas.Count)
        {
            return aplicadas;
        }

        if (faltantes.Count > 0)
        {
            throw CrearErrorEsquemaIncompleto(contexto, esquema!, faltantes);
        }

        if (soloLectura)
        {
            // La verificacion del arranque no debe escribir: sin historial no hay fila
            // de linea base, asi que 0000_Inicial se informa como pendiente.
            return aplicadas;
        }

        HistoryRow fila = CrearFilaInicial(contexto);
        string tablaHistorial = NombreTablaHistorial(contexto);
        if (!existentes.Contains(tablaHistorial))
        {
            await historial.CreateAsync(cancellationToken);
        }

        await EjecutarAsync(contexto, historial.GetInsertScript(fila), cancellationToken);
        return [fila];
    }

    private static bool Preparar(
        DbContext contexto,
        out string? esquema,
        out IReadOnlyList<string> esperadas)
    {
        esquema = null;
        esperadas = [];

        if (contexto is not IContextoConComponenteMigracion componente
            || string.IsNullOrWhiteSpace(componente.Esquema)
            || componente.TablasEsperadas.Count == 0)
        {
            return false;
        }

        esquema = componente.Esquema;
        esperadas = componente.TablasEsperadas;
        return true;
    }

    private static HistoryRow CrearFilaInicial(DbContext contexto)
    {
        string? migracion = contexto.GetService<IMigrationsAssembly>()
            .Migrations
            .Keys
            .FirstOrDefault(clave => clave.EndsWith(SufijoInicial, StringComparison.Ordinal));

        if (migracion is null)
        {
            throw new InvalidOperationException(
                $"No se encontro la migracion '{SufijoInicial[1..]}' para marcar la linea base.");
        }

        return new HistoryRow(migracion, ProductInfo.GetVersion());
    }

    private static string NombreTablaHistorial(DbContext contexto)
    {
        return contexto is IContextoConComponenteMigracion
            {
                Componente: ComponenteMigracion.Infobip
            }
            ? OpcionesContextoMigracion.TablaHistorialInfobip
            : OpcionesContextoMigracion.TablaHistorialMensajeria;
    }

    private static InvalidOperationException CrearErrorEsquemaIncompleto(
        DbContext contexto,
        string esquema,
        IReadOnlyCollection<string> faltantes)
    {
        string lista = string.Join(", ", faltantes);
        string mensaje = contexto is IContextoConComponenteMigracion
            {
                Componente: ComponenteMigracion.Infobip
            }
            ? $"El modulo Infobip del esquema '{esquema}' esta incompleto. Objetos faltantes: {lista}."
            : $"El esquema '{esquema}' de mensajeria esta incompleto. Objetos faltantes: {lista}.";
        return new InvalidOperationException(mensaje);
    }

    private static HashSet<string> ObtenerTablasExistentes(DbContext contexto, string esquema)
    {
        DbConnection conexion = contexto.Database.GetDbConnection();
        bool cerrar = conexion.State != System.Data.ConnectionState.Open;
        if (cerrar)
        {
            conexion.Open();
        }

        try
        {
            using DbCommand comando = conexion.CreateCommand();
            comando.CommandText = SqlTablas;
            comando.Transaction = contexto.Database.CurrentTransaction?.GetDbTransaction();
            AgregarParametroEsquema(comando, esquema);
            using DbDataReader lector = comando.ExecuteReader();
            return LeerTablas(lector);
        }
        finally
        {
            if (cerrar)
            {
                conexion.Close();
            }
        }
    }

    private static async Task<HashSet<string>> ObtenerTablasExistentesAsync(
        DbContext contexto,
        string esquema,
        CancellationToken cancellationToken)
    {
        DbConnection conexion = contexto.Database.GetDbConnection();
        bool cerrar = conexion.State != System.Data.ConnectionState.Open;
        if (cerrar)
        {
            await conexion.OpenAsync(cancellationToken);
        }

        try
        {
            await using DbCommand comando = conexion.CreateCommand();
            comando.CommandText = SqlTablas;
            comando.Transaction = contexto.Database.CurrentTransaction?.GetDbTransaction();
            AgregarParametroEsquema(comando, esquema);
            await using DbDataReader lector = await comando.ExecuteReaderAsync(cancellationToken);
            return await LeerTablasAsync(lector, cancellationToken);
        }
        finally
        {
            if (cerrar)
            {
                await conexion.CloseAsync();
            }
        }
    }

    private static HashSet<string> LeerTablas(DbDataReader lector)
    {
        HashSet<string> tablas = new(StringComparer.OrdinalIgnoreCase);
        while (lector.Read())
        {
            tablas.Add(lector.GetString(0));
        }

        return tablas;
    }

    private static async Task<HashSet<string>> LeerTablasAsync(
        DbDataReader lector,
        CancellationToken cancellationToken)
    {
        HashSet<string> tablas = new(StringComparer.OrdinalIgnoreCase);
        while (await lector.ReadAsync(cancellationToken))
        {
            tablas.Add(lector.GetString(0));
        }

        return tablas;
    }

    private static void AgregarParametroEsquema(DbCommand comando, string esquema)
    {
        DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = "@esquema";
        parametro.Value = esquema;
        comando.Parameters.Add(parametro);
    }

    private static void Ejecutar(DbContext contexto, string sql)
    {
        DbConnection conexion = contexto.Database.GetDbConnection();
        bool cerrar = conexion.State != System.Data.ConnectionState.Open;
        if (cerrar)
        {
            conexion.Open();
        }

        try
        {
            using DbCommand comando = conexion.CreateCommand();
            comando.CommandText = sql;
            comando.Transaction = contexto.Database.CurrentTransaction?.GetDbTransaction();
            comando.ExecuteNonQuery();
        }
        finally
        {
            if (cerrar)
            {
                conexion.Close();
            }
        }
    }

    private static async Task EjecutarAsync(
        DbContext contexto,
        string sql,
        CancellationToken cancellationToken)
    {
        DbConnection conexion = contexto.Database.GetDbConnection();
        bool cerrar = conexion.State != System.Data.ConnectionState.Open;
        if (cerrar)
        {
            await conexion.OpenAsync(cancellationToken);
        }

        try
        {
            await using DbCommand comando = conexion.CreateCommand();
            comando.CommandText = sql;
            comando.Transaction = contexto.Database.CurrentTransaction?.GetDbTransaction();
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (cerrar)
            {
                await conexion.CloseAsync();
            }
        }
    }

    private const string SqlTablas = """
        SELECT TABLE_NAME
        FROM INFORMATION_SCHEMA.TABLES
        WHERE TABLE_SCHEMA = @esquema
          AND TABLE_TYPE = 'BASE TABLE'
        """;
}
