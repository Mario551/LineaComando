namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;

public interface ICacheVentanaAgenteOpenCode
{
    Task<int?> ObtenerLimiteVentanaTokensAsync(
        string claveCache,
        Func<CancellationToken, Task<int?>> resolverAsync,
        CancellationToken cancellationToken);
}
