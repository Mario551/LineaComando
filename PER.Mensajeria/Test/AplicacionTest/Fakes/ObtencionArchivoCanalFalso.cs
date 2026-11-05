using PER.Mensajeria.API.Canal;

namespace AplicacionTest.Fakes;

/// <summary>Obtencion de archivos de canal controlada por la prueba.</summary>
public sealed class ObtencionArchivoCanalFalso : IObtencionArchivoCanal
{
    private readonly Func<int, ContenidoArchivoCanal> responder;

    public ObtencionArchivoCanalFalso(string proveedor, ContenidoArchivoCanal contenido)
        : this(proveedor, _ => contenido)
    {
    }

    public ObtencionArchivoCanalFalso(
        string proveedor,
        Func<int, ContenidoArchivoCanal> responder)
    {
        Proveedor = proveedor;
        this.responder = responder;
    }

    public string Proveedor { get; }

    public int Llamadas { get; private set; }

    public List<string> UbicacionesSolicitadas { get; } = [];

    public long? TamanoMaximoRecibido { get; private set; }

    public Task<ContenidoArchivoCanal> DescargarAsync(
        string ubicacion,
        long tamanoMaximoBytes,
        CancellationToken cancellationToken)
    {
        Llamadas++;
        UbicacionesSolicitadas.Add(ubicacion);
        TamanoMaximoRecibido = tamanoMaximoBytes;
        return Task.FromResult(responder(Llamadas));
    }
}
