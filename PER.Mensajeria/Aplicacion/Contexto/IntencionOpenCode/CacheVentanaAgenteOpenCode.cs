using System.Collections.Concurrent;

namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;

public sealed class CacheVentanaAgenteOpenCode : ICacheVentanaAgenteOpenCode
{
    private static readonly TimeSpan TtlPositivoPorDefecto = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan TtlNegativoPorDefecto = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, EntradaCache> entradas = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> semaforos = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan ttlPositivo;
    private readonly TimeSpan ttlNegativo;

    public CacheVentanaAgenteOpenCode()
        : this(TimeProvider.System, TtlPositivoPorDefecto, TtlNegativoPorDefecto)
    {
    }

    private CacheVentanaAgenteOpenCode(
        TimeProvider timeProvider,
        TimeSpan ttlPositivo,
        TimeSpan ttlNegativo)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (ttlPositivo <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(ttlPositivo));
        }

        if (ttlNegativo <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(ttlNegativo));
        }

        this.timeProvider = timeProvider;
        this.ttlPositivo = ttlPositivo;
        this.ttlNegativo = ttlNegativo;
    }

    public static CacheVentanaAgenteOpenCode CrearConExpiracion(
        TimeProvider timeProvider,
        TimeSpan ttlPositivo,
        TimeSpan ttlNegativo)
    {
        return new CacheVentanaAgenteOpenCode(timeProvider, ttlPositivo, ttlNegativo);
    }

    public async Task<int?> ObtenerLimiteVentanaTokensAsync(
        string claveCache,
        Func<CancellationToken, Task<int?>> resolverAsync,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveCache);
        ArgumentNullException.ThrowIfNull(resolverAsync);
        claveCache = claveCache.Trim();

        DateTimeOffset ahora = timeProvider.GetUtcNow();
        if (entradas.TryGetValue(claveCache, out EntradaCache entrada)
            && ahora < entrada.ExpiraEnUtc)
        {
            return entrada.LimiteVentanaTokens;
        }

        SemaphoreSlim semaforo = semaforos.GetOrAdd(claveCache, _ => new SemaphoreSlim(1, 1));
        await semaforo.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DateTimeOffset ahoraDentro = timeProvider.GetUtcNow();
            if (entradas.TryGetValue(claveCache, out entrada)
                && ahoraDentro < entrada.ExpiraEnUtc)
            {
                return entrada.LimiteVentanaTokens;
            }

            int? resuelto = await resolverAsync(cancellationToken).ConfigureAwait(false);
            DateTimeOffset ahoraDespues = timeProvider.GetUtcNow();
            if (resuelto is > 0)
            {
                entradas[claveCache] = new EntradaCache(
                    resuelto.Value,
                    ahoraDespues.Add(ttlPositivo));
                return resuelto.Value;
            }

            entradas[claveCache] = new EntradaCache(
                null,
                ahoraDespues.Add(ttlNegativo));
            return null;
        }
        finally
        {
            semaforo.Release();
        }
    }

    private readonly record struct EntradaCache(
        int? LimiteVentanaTokens,
        DateTimeOffset ExpiraEnUtc);
}
