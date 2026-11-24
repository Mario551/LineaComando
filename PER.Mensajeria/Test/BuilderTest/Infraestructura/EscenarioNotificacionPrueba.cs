using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;

namespace BuilderTest.Infraestructura;

/// <summary>
/// Base de datos aislada y proveedor de servicios con el worker de notificaciones
/// configurado, para las pruebas de entrega.
/// </summary>
public sealed class EscenarioNotificacionPrueba : IAsyncDisposable
{
    private readonly EsquemaPruebaMensajeria esquema;
    private readonly ServiceProvider proveedor;

    private EscenarioNotificacionPrueba(
        EsquemaPruebaMensajeria esquema,
        TimeProviderPrueba reloj,
        ServiceProvider proveedor)
    {
        this.esquema = esquema;
        this.proveedor = proveedor;
        Reloj = reloj;
    }

    public TimeProviderPrueba Reloj { get; }

    public static IEnumerable<object[]> Motores
    {
        get
        {
            yield return [MotorBaseDatosMigracion.PostgreSql];
            yield return [MotorBaseDatosMigracion.SqlServer];
        }
    }

    public static async Task<EscenarioNotificacionPrueba> CrearAsync(
        MotorBaseDatosMigracion motor,
        IPasarelaNotificacionAdministrador pasarela,
        IInterceptor? interceptor = null)
    {
        EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
            motor,
            "notif_worker");
        TimeProviderPrueba reloj = new(
            new DateTimeOffset(2026, 10, 29, 12, 0, 0, TimeSpan.Zero));

        ServiceCollection servicios = new();
        servicios.AddLogging();
        servicios.AddSingleton<TimeProvider>(reloj);
        servicios.AddSingleton<IPasarelaNotificacionAdministrador>(pasarela);
        servicios.AgregarMensajeria(builder =>
        {
            if (motor == MotorBaseDatosMigracion.PostgreSql)
            {
                builder.UsarPostgreSQL(esquema.ConnectionString, esquema.Esquema);
            }
            else
            {
                builder.UsarSqlServer(esquema.ConnectionString, esquema.Esquema);
            }

            builder.AgregarWorkerOrquestador();
            builder.ConfigurarNotificacionAdministrador(
                new ConfiguracionNotificacionAdministrador
                {
                    MaximoIntentos = 5,
                    EsperaReintento = TimeSpan.FromSeconds(1),
                    IntervaloSondeo = TimeSpan.FromSeconds(1),
                    TamanoLote = 10
                });
        });

        if (interceptor is not null)
        {
            servicios.ConfigureDbContext<MensajeriaContextoDB>(opciones => opciones.AddInterceptors(interceptor));
        }

        ServiceProvider proveedor = servicios.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true
            });

        return new EscenarioNotificacionPrueba(esquema, reloj, proveedor);
    }

    public NotificacionAdministradorWorker CrearWorker()
    {
        return ActivatorUtilities.CreateInstance<NotificacionAdministradorWorker>(proveedor);
    }

    public async Task<long> RegistrarAsync(
        string tipo,
        string resumen,
        DateTime fechaCreacion,
        IReadOnlyList<DatoNotificacionAdministrador> datos,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope alcance = proveedor.CreateAsyncScope();
        IRegistroNotificacionAdministrador registro = alcance.ServiceProvider
            .GetRequiredService<IRegistroNotificacionAdministrador>();

        return await registro.RegistrarAsync(
            new SolicitudRegistroNotificacionAdministrador
            {
                Tipo = tipo,
                Resumen = resumen,
                FechaCreacion = fechaCreacion,
                Datos = datos
            },
            cancellationToken);
    }

    public async Task CambiarEstadoAsync(
        long idNotificacion,
        string estado,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope alcance = proveedor.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        DAONotificacionAdministrador notificacion = await contexto
            .NotificacionesAdministrador
            .SingleAsync(
                notificacionActual => notificacionActual.ID == idNotificacion,
                cancellationToken);
        notificacion.IDEstadoNotificacionAdministrador = estado;
        await contexto.SaveChangesAsync(cancellationToken);
    }

    public async Task<DAONotificacionAdministrador> ObtenerAsync(
        long idNotificacion,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope alcance = proveedor.CreateAsyncScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();

        return await contexto
            .NotificacionesAdministrador
            .AsNoTracking()
            .Include(notificacion => notificacion.Datos)
            .SingleAsync(
                notificacionActual => notificacionActual.ID == idNotificacion,
                cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await proveedor.DisposeAsync();
        await esquema.DisposeAsync();
    }
}

/// <summary>Reloj fijo para que las fechas de las pruebas sean deterministas.</summary>
public sealed class TimeProviderPrueba : TimeProvider
{
    public TimeProviderPrueba(DateTimeOffset ahora, TimeZoneInfo? zonaHorariaLocal = null)
    {
        Ahora = ahora;
        ZonaHorariaLocal = zonaHorariaLocal ?? TimeZoneInfo.Utc;
    }

    public DateTimeOffset Ahora { get; set; }

    public TimeZoneInfo ZonaHorariaLocal { get; }

    public override DateTimeOffset GetUtcNow()
    {
        return Ahora;
    }

    public override TimeZoneInfo LocalTimeZone => ZonaHorariaLocal;
}
