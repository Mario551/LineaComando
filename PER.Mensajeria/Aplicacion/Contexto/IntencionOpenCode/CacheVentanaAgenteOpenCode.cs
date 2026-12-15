namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;

public sealed class CacheVentanaAgenteOpenCode : ICacheVentanaAgenteOpenCode
{
    public Task<int?> ObtenerLimiteVentanaTokensAsync(
        string claveCache,
        Func<CancellationToken, Task<int?>> resolverAsync,
        CancellationToken cancellationToken)
    {
        return Task.FromResult<int?>(null);
    }
}
