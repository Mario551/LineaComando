using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Datos.Infobip.Migraciones;

namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Aplica y consulta las migraciones de mensajeria por codigo. La usan las pruebas y la
/// verificacion del arranque; comparte la configuracion con el bundle (<see cref="OpcionesContextoMigracion"/>).
/// </summary>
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
