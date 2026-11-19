using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PER.Mensajeria.Datos.Infobip.Migraciones;

namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>La usan las pruebas y la verificación del arranque, con la misma configuración que el bundle.</summary>
public sealed class MigradorMensajeria
{
    public async Task MigrarAsync(
        MotorBaseDatosMigracion motor,
        string cadenaConexion,
        string esquema,
        bool incluirInfobip,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cadenaConexion);
        ArgumentException.ThrowIfNullOrWhiteSpace(esquema);
        string esquemaNormalizado = esquema.Trim();

        await using (ContextoMigracionMensajeria contextoMensajeria = CrearContextoMensajeria(
            motor,
            cadenaConexion,
            esquemaNormalizado))
        {
            await contextoMensajeria.Database.MigrateAsync(cancellationToken);
        }

        if (!incluirInfobip)
        {
            return;
        }

        await using ContextoMigracionInfobip contextoInfobip = CrearContextoInfobip(
            motor,
            cadenaConexion,
            esquemaNormalizado);
        await contextoInfobip.Database.MigrateAsync(cancellationToken);
    }

    /// <summary>Incluida la de destino, cuyo nombre va sin prefijo de fecha (p. ej. 0000_Inicial).</summary>
    public async Task MigrarHastaAsync(
        MotorBaseDatosMigracion motor,
        string cadenaConexion,
        string esquema,
        ComponenteMigracion componente,
        string migracionDestino,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cadenaConexion);
        ArgumentException.ThrowIfNullOrWhiteSpace(esquema);
        ArgumentException.ThrowIfNullOrWhiteSpace(migracionDestino);
        string esquemaNormalizado = esquema.Trim();

        await using DbContext contexto = componente == ComponenteMigracion.Infobip
            ? CrearContextoInfobip(motor, cadenaConexion, esquemaNormalizado)
            : CrearContextoMensajeria(motor, cadenaConexion, esquemaNormalizado);

        IReadOnlyDictionary<string, System.Reflection.TypeInfo> migraciones = contexto
            .GetService<IMigrationsAssembly>()
            .Migrations;
        string? idCompleto = migraciones.Keys.FirstOrDefault(migracion =>
            string.Equals(migracion, migracionDestino, StringComparison.Ordinal)
            || migracion.EndsWith("_" + migracionDestino, StringComparison.Ordinal));

        if (idCompleto is null)
        {
            string disponibles = string.Join(
                ", ",
                migraciones.Keys.Select(QuitarPrefijoFecha).Order(StringComparer.Ordinal));
            throw new InvalidOperationException(
                $"La migracion '{migracionDestino}' no existe en el componente {componente}. "
                + $"Migraciones disponibles: {disponibles}.");
        }

        await contexto.GetService<IMigrator>().MigrateAsync(idCompleto, cancellationToken);
    }

    /// <summary>Sin prefijo de fecha y sin conectar, para que las pruebas no fijen la lista a mano.</summary>
    public IReadOnlyList<string> ObtenerMigraciones(
        MotorBaseDatosMigracion motor,
        ComponenteMigracion componente)
    {
        string cadenaConexion = motor == MotorBaseDatosMigracion.PostgreSql
            ? OpcionesContextoMigracion.CadenaConexionRellenoPostgreSql
            : OpcionesContextoMigracion.CadenaConexionRellenoSqlServer;

        using DbContext contexto = componente == ComponenteMigracion.Infobip
            ? CrearContextoInfobip(motor, cadenaConexion, string.Empty)
            : CrearContextoMensajeria(motor, cadenaConexion, string.Empty);

        return contexto.Database
            .GetMigrations()
            .Select(QuitarPrefijoFecha)
            .ToList();
    }

    public async Task<IReadOnlyList<string>> ObtenerPendientesAsync(
        MotorBaseDatosMigracion motor,
        string cadenaConexion,
        string esquema,
        ComponenteMigracion componente,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cadenaConexion);
        ArgumentException.ThrowIfNullOrWhiteSpace(esquema);
        string esquemaNormalizado = esquema.Trim();

        await using DbContext contexto = componente == ComponenteMigracion.Infobip
            ? CrearContextoInfobip(motor, cadenaConexion, esquemaNormalizado, soloLecturaHistorial: true)
            : CrearContextoMensajeria(motor, cadenaConexion, esquemaNormalizado, soloLecturaHistorial: true);

        IEnumerable<string> pendientes = await contexto.Database
            .GetPendingMigrationsAsync(cancellationToken);

        return pendientes
            .Select(QuitarPrefijoFecha)
            .ToList();
    }

    private static string QuitarPrefijoFecha(string migracion)
    {
        int separador = migracion.IndexOf('_', StringComparison.Ordinal);
        return separador >= 0 ? migracion[(separador + 1)..] : migracion;
    }

    private static ContextoMigracionMensajeria CrearContextoMensajeria(
        MotorBaseDatosMigracion motor,
        string cadenaConexion,
        string esquema,
        bool soloLecturaHistorial = false)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptionsBuilder<ContextoMigracionMensajeriaPostgreSql> builder = new();
            OpcionesContextoMigracion.Configurar(
                builder,
                motor,
                cadenaConexion,
                esquema,
                OpcionesContextoMigracion.TablaHistorialMensajeria,
                soloLecturaHistorial);
            return new ContextoMigracionMensajeriaPostgreSql(builder.Options, esquema);
        }

        DbContextOptionsBuilder<ContextoMigracionMensajeriaSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            cadenaConexion,
            esquema,
            OpcionesContextoMigracion.TablaHistorialMensajeria,
            soloLecturaHistorial);
        return new ContextoMigracionMensajeriaSqlServer(builderSqlServer.Options, esquema);
    }

    private static ContextoMigracionInfobip CrearContextoInfobip(
        MotorBaseDatosMigracion motor,
        string cadenaConexion,
        string esquema,
        bool soloLecturaHistorial = false)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptionsBuilder<ContextoMigracionInfobipPostgreSql> builder = new();
            OpcionesContextoMigracion.Configurar(
                builder,
                motor,
                cadenaConexion,
                esquema,
                OpcionesContextoMigracion.TablaHistorialInfobip,
                soloLecturaHistorial);
            return new ContextoMigracionInfobipPostgreSql(builder.Options, esquema);
        }

        DbContextOptionsBuilder<ContextoMigracionInfobipSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            cadenaConexion,
            esquema,
            OpcionesContextoMigracion.TablaHistorialInfobip,
            soloLecturaHistorial);
        return new ContextoMigracionInfobipSqlServer(builderSqlServer.Options, esquema);
    }
}
