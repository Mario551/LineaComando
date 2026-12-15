using System.Collections.Concurrent;

namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;

public sealed class CacheVentanaAgenteOpenCode : ICacheVentanaAgenteOpenCode
{
    private readonly ConcurrentDictionary<string, int> limites = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> semaforos = new(StringComparer.OrdinalIgnoreCase);

    public static CacheVentanaAgenteOpenCode CrearConExpiracion(TimeProvider timeProvider, TimeSpan ttlPositivo, TimeSpan ttlNegativo) => new();

    public async Task<int?> ObtenerLimiteVentanaTokensAsync(
        string claveCache,
        Func<CancellationToken, Task<int?>> resolverAsync,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveCache);
        ArgumentNullException.ThrowIfNull(resolverAsync);
        claveCache = claveCache.Trim();

        if (limites.TryGetValue(claveCache, out int limiteCacheado))
        {
            return limiteCacheado;
        }

        SemaphoreSlim semaforo = semaforos.GetOrAdd(claveCache, _ => new SemaphoreSlim(1, 1));
        await semaforo.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (limites.TryGetValue(claveCache, out limiteCacheado))
            {
                return limiteCacheado;
            }

            int? resuelto = await resolverAsync(cancellationToken).ConfigureAwait(false);
            if (resuelto is > 0)
            {
                limites[claveCache] = resuelto.Value;
                return resuelto;
            }

            return resuelto;
        }
        finally
        {
            semaforo.Release();
        }
    }
}
