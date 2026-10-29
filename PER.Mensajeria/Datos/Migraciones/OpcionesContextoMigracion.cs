using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PER.Mensajeria.Datos.Migraciones;

public enum MotorBaseDatosMigracion
{
    PostgreSql,
    SqlServer
}

/// <summary>
/// Punto unico de configuracion de los contextos de migracion. Lo usan las factorias
/// de diseno y el codigo que aplica las migraciones, para que ambos creen exactamente
/// el mismo contexto (generador SQL, cache de modelo e historial incluidos).
/// </summary>
public static class OpcionesContextoMigracion
{
    public const string ArgumentoEsquema = "--esquema";
    public const string TablaHistorialMensajeria = "per_migraciones_mensajeria";
    public const string TablaHistorialInfobip = "per_migraciones_infobip";

    /// <summary>
    /// Cadena de relleno: en <c>migrations add</c> no se conecta y en el bundle la
    /// sustituye <c>--connection</c>.
    /// </summary>
    public const string CadenaConexionRellenoPostgreSql =
        "Host=localhost;Database=per_mensajeria_migraciones;Username=migraciones;Password=migraciones";

    public const string CadenaConexionRellenoSqlServer =
        "Server=localhost;Database=per_mensajeria_migraciones;User Id=migraciones;Password=migraciones;TrustServerCertificate=True";

    public static void Configurar(
        DbContextOptionsBuilder builder,
        MotorBaseDatosMigracion motor,
        string cadenaConexion,
        string? esquema,
        string tablaHistorial,
        bool soloLecturaHistorial = false)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(cadenaConexion);
        ArgumentException.ThrowIfNullOrWhiteSpace(tablaHistorial);
        string? esquemaNormalizado = string.IsNullOrWhiteSpace(esquema) ? null : esquema;

        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            builder.UseNpgsql(
                cadenaConexion,
                opciones => opciones.MigrationsHistoryTable(tablaHistorial, esquemaNormalizado));
            builder.ReplaceService<IMigrationsSqlGenerator, GeneradorSqlMigracionPostgreSql>();
            if (soloLecturaHistorial)
            {
                builder.ReplaceService<IHistoryRepository, HistorialMigracionesSoloLecturaPostgreSql>();
            }
            else
            {
                builder.ReplaceService<IHistoryRepository, HistorialMigracionesConLineaBasePostgreSql>();
            }
        }
        else
        {
            builder.UseSqlServer(
                cadenaConexion,
                opciones => opciones.MigrationsHistoryTable(tablaHistorial, esquemaNormalizado));
            builder.ReplaceService<IMigrationsSqlGenerator, GeneradorSqlMigracionSqlServer>();
            if (soloLecturaHistorial)
            {
                builder.ReplaceService<IHistoryRepository, HistorialMigracionesSoloLecturaSqlServer>();
            }
            else
            {
                builder.ReplaceService<IHistoryRepository, HistorialMigracionesConLineaBaseSqlServer>();
            }
        }

        builder.ReplaceService<IModelCacheKeyFactory, ModeloCachePorEsquema>();
        builder.ConfigureWarnings(advertencias =>
            advertencias.Ignore(RelationalEventId.PendingModelChangesWarning));
    }

    /// <summary>
    /// Lee <c>--esquema nombre</c> o <c>--esquema=nombre</c> de los argumentos que el
    /// bundle recibe despues de <c>--</c>. Sin argumento devuelve <c>null</c>, que es
    /// el modo de generacion de migraciones.
    /// </summary>
    public static string? LeerEsquema(string[]? args)
    {
        if (args is null)
        {
            return null;
        }

        for (int indice = 0; indice < args.Length; indice++)
        {
            string argumento = args[indice];

            if (argumento.Equals(ArgumentoEsquema, StringComparison.OrdinalIgnoreCase))
            {
                string? valor = indice + 1 < args.Length ? args[indice + 1] : null;
                return string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
            }

            string prefijo = ArgumentoEsquema + "=";
            if (argumento.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase))
            {
                string valor = argumento[prefijo.Length..];
                return string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
            }
        }

        return null;
    }
}
