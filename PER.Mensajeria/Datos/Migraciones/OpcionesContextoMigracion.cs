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

/// <summary>La usan las factorías de diseño y la aplicación de migraciones para crear el mismo contexto.</summary>
public static class OpcionesContextoMigracion
{
    public const string ArgumentoEsquema = "--esquema";
    public const string TablaHistorialMensajeria = "per_migraciones_mensajeria";
    public const string TablaHistorialInfobip = "per_migraciones_infobip";

    /// <summary>En migrations add no se conecta y en el bundle la sustituye --connection.</summary>
    public const string CadenaConexionRellenoPostgreSql =
        "Host=localhost;Database=per_mensajeria_migraciones;Username=migraciones;Password=migraciones";

    public const string CadenaConexionRellenoSqlServer =
        "Server=localhost;Database=per_mensajeria_migraciones;User Id=migraciones;Password=migraciones;TrustServerCertificate=True";

    /// <summary>Si está, las factorías la usan en lugar de la de relleno: así migrar.sh no pasa --connection al efbundle.</summary>
    public const string VariableConexion = "PER_CONEXION";

    public static string CadenaConexionDesdeEntorno(string relleno)
    {
        string? conexion = Environment.GetEnvironmentVariable(VariableConexion);
        return string.IsNullOrWhiteSpace(conexion) ? relleno : conexion;
    }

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

    /// <summary>--esquema nombre o --esquema=nombre tras el --; null es el modo de generación.</summary>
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
