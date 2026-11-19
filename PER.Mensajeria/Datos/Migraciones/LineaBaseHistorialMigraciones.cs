using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Si el esquema ya lo crearon los inicializadores anteriores, marca <c>0000_Inicial</c>
/// como aplicada sin ejecutarla; si solo existe una parte, aborta.
/// </summary>
internal static class LineaBaseHistorialMigraciones
{
    private const string SufijoInicial = "_0000_Inicial";

    private const string SqlTablas = """
        SELECT TABLE_NAME
        FROM INFORMATION_SCHEMA.TABLES
        WHERE TABLE_SCHEMA = {0}
          AND TABLE_TYPE = 'BASE TABLE'
        """;

    // Sin esquema, un bundle lanzado sin --esquema crearia las tablas en el esquema por defecto.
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

    public static void CrearEsquema(DbContext contexto, Func<string, string> sqlCrear)
    {
        if (Esquema(contexto) is { } esquema)
        {
            SqlContextoMigracion.Ejecutar(contexto, sqlCrear(esquema));
        }
    }

    public static async Task CrearEsquemaAsync(
        DbContext contexto,
        Func<string, string> sqlCrear,
        CancellationToken cancellationToken)
    {
        if (Esquema(contexto) is { } esquema)
        {
            await SqlContextoMigracion.EjecutarAsync(contexto, sqlCrear(esquema), cancellationToken);
        }
    }

    public static IReadOnlyList<HistoryRow> Completar(
        IHistoryRepository historial,
        DbContext contexto,
        IReadOnlyList<HistoryRow> aplicadas,
        bool soloLectura)
    {
        if (aplicadas.Count > 0 || ComponenteConTablas(contexto) is not { } componente)
        {
            return aplicadas;
        }

        HashSet<string> existentes = SqlContextoMigracion.LeerTextos(contexto, SqlTablas, componente.Esquema!);
        if (!DebeMarcarLineaBase(componente, existentes, soloLectura))
        {
            return aplicadas;
        }

        HistoryRow fila = CrearFilaInicial(contexto);
        if (!existentes.Contains(NombreTablaHistorial(componente)))
        {
            historial.Create();
        }

        SqlContextoMigracion.Ejecutar(contexto, historial.GetInsertScript(fila));
        return [fila];
    }

    public static async Task<IReadOnlyList<HistoryRow>> CompletarAsync(
        IHistoryRepository historial,
        DbContext contexto,
        IReadOnlyList<HistoryRow> aplicadas,
        bool soloLectura,
        CancellationToken cancellationToken)
    {
        if (aplicadas.Count > 0 || ComponenteConTablas(contexto) is not { } componente)
        {
            return aplicadas;
        }

        HashSet<string> existentes = await SqlContextoMigracion.LeerTextosAsync(
            contexto,
            SqlTablas,
            cancellationToken,
            componente.Esquema!);
        if (!DebeMarcarLineaBase(componente, existentes, soloLectura))
        {
            return aplicadas;
        }

        HistoryRow fila = CrearFilaInicial(contexto);
        if (!existentes.Contains(NombreTablaHistorial(componente)))
        {
            await historial.CreateAsync(cancellationToken);
        }

        await SqlContextoMigracion.EjecutarAsync(contexto, historial.GetInsertScript(fila), cancellationToken);
        return [fila];
    }

    private static string? Esquema(DbContext contexto)
    {
        string? esquema = (contexto as IContextoConEsquema)?.Esquema;
        return string.IsNullOrWhiteSpace(esquema) ? null : esquema;
    }

    private static IContextoConComponenteMigracion? ComponenteConTablas(DbContext contexto)
    {
        return contexto is IContextoConComponenteMigracion componente
            && !string.IsNullOrWhiteSpace(componente.Esquema)
            && componente.TablasEsperadas.Count > 0
                ? componente
                : null;
    }

    // Esquema vacio: se migra desde cero. En solo lectura no se escribe la fila,
    // asi que 0000_Inicial se informa como pendiente.
    private static bool DebeMarcarLineaBase(
        IContextoConComponenteMigracion componente,
        HashSet<string> existentes,
        bool soloLectura)
    {
        List<string> faltantes = componente.TablasEsperadas
            .Where(tabla => !existentes.Contains(tabla))
            .ToList();
        if (faltantes.Count == componente.TablasEsperadas.Count)
        {
            return false;
        }

        if (faltantes.Count > 0)
        {
            throw CrearErrorEsquemaIncompleto(componente, faltantes);
        }

        return !soloLectura;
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

    private static string NombreTablaHistorial(IContextoConComponenteMigracion componente)
    {
        return componente.Componente == ComponenteMigracion.Infobip
            ? OpcionesContextoMigracion.TablaHistorialInfobip
            : OpcionesContextoMigracion.TablaHistorialMensajeria;
    }

    private static InvalidOperationException CrearErrorEsquemaIncompleto(
        IContextoConComponenteMigracion componente,
        IReadOnlyCollection<string> faltantes)
    {
        string lista = string.Join(", ", faltantes);
        string mensaje = componente.Componente == ComponenteMigracion.Infobip
            ? $"El modulo Infobip del esquema '{componente.Esquema}' esta incompleto. Objetos faltantes: {lista}."
            : $"El esquema '{componente.Esquema}' de mensajeria esta incompleto. Objetos faltantes: {lista}.";
        return new InvalidOperationException(mensaje);
    }
}
