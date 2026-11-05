namespace PER.Mensajeria.API.Canal;

/// <summary>
/// Obtiene el contenido de un archivo alojado en un canal. Cada canal registra su
/// propia implementacion; el nucleo no conoce ningun proveedor concreto.
/// </summary>
public interface IObtencionArchivoCanal
{
    /// <summary>Proveedor del archivo, por ejemplo <c>infobip</c>.</summary>
    string Proveedor { get; }

    /// <summary>
    /// Descarga el archivo de la ubicacion indicada sin superar
    /// <paramref name="tamanoMaximoBytes"/>.
    /// </summary>
    Task<ContenidoArchivoCanal> DescargarAsync(
        string ubicacion,
        long tamanoMaximoBytes,
        CancellationToken cancellationToken);
}
