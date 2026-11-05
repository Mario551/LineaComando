namespace AplicacionTest.Infraestructura;

/// <summary>
/// Reloj fijo cuyos temporizadores se disparan de inmediato, para que las esperas
/// entre reintentos no alarguen las pruebas.
/// </summary>
public sealed class TimeProviderInmediatoPrueba : TimeProvider
{
    public TimeProviderInmediatoPrueba(
        DateTimeOffset? ahora = null,
        TimeZoneInfo? zonaHorariaLocal = null)
    {
        Ahora = ahora ?? new DateTimeOffset(2026, 11, 5, 10, 0, 0, TimeSpan.Zero);
        ZonaHorariaLocal = zonaHorariaLocal ?? TimeZoneInfo.Utc;
    }

    public DateTimeOffset Ahora { get; set; }

    public TimeZoneInfo ZonaHorariaLocal { get; }

    public int TemporizadoresCreados { get; private set; }

    public override DateTimeOffset GetUtcNow()
    {
        return Ahora;
    }

    public override TimeZoneInfo LocalTimeZone => ZonaHorariaLocal;

    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period)
    {
        TemporizadoresCreados++;
        return new TemporizadorInmediato(callback, state);
    }

    private sealed class TemporizadorInmediato : ITimer
    {
        public TemporizadorInmediato(TimerCallback callback, object? state)
        {
            ThreadPool.QueueUserWorkItem(_ => callback(state));
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            return true;
        }

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}
