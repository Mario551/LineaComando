namespace PER.Mensajeria.API.Canal;

public interface IObtencionArchivoCanal
{
    string Proveedor { get; }

    Task<ContenidoArchivoCanal> DescargarAsync(
        string ubicacion,
        long tamanoMaximoBytes,
        CancellationToken cancellationToken);
}
