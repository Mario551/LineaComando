using PER.Mensajeria.Aplicacion.Archivos;

namespace AplicacionTest.Fakes;

/// <summary>Almacenamiento en memoria para las pruebas de preparacion de archivos.</summary>
public sealed class AlmacenamientoArchivosFalso : IAlmacenamientoArchivosMensajeria
{
    private readonly Dictionary<string, byte[]> archivos = new(StringComparer.Ordinal);

    public string Nombre { get; set; } = "almacenamiento_falso";

    public string UbicacionDevuelta { get; set; } = "falso/archivo";

    public List<string> TiposContenidoGuardados { get; } = [];

    public List<string?> NombresSugeridos { get; } = [];

    public List<string> Lecturas { get; } = [];

    public void Agregar(string ubicacion, byte[] datos)
    {
        archivos[ubicacion] = datos;
    }

    public Task<string> GuardarAsync(
        byte[] datos,
        string tipoContenido,
        string? nombreSugerido,
        CancellationToken cancellationToken)
    {
        archivos[UbicacionDevuelta] = datos;
        TiposContenidoGuardados.Add(tipoContenido);
        NombresSugeridos.Add(nombreSugerido);
        return Task.FromResult(UbicacionDevuelta);
    }

    public Task<byte[]> ObtenerAsync(string ubicacion, CancellationToken cancellationToken)
    {
        Lecturas.Add(ubicacion);
        if (!archivos.TryGetValue(ubicacion, out byte[]? datos))
        {
            throw new FileNotFoundException("No existe el archivo en el almacenamiento falso.", ubicacion);
        }

        return Task.FromResult(datos);
    }

    public Task EliminarAsync(string ubicacion, CancellationToken cancellationToken)
    {
        archivos.Remove(ubicacion);
        return Task.CompletedTask;
    }
}
