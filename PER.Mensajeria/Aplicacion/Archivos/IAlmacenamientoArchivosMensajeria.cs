namespace PER.Mensajeria.Aplicacion.Archivos;

/// <summary>Como máximo se registra una implementación.</summary>
public interface IAlmacenamientoArchivosMensajeria
{
    /// <summary>Se persiste en proveedor_almacenamiento.</summary>
    string Nombre { get; }

    Task<string> GuardarAsync(
        byte[] datos,
        string tipoContenido,
        string? nombreSugerido,
        CancellationToken cancellationToken);

    Task<byte[]> ObtenerAsync(string ubicacion, CancellationToken cancellationToken);

    Task EliminarAsync(string ubicacion, CancellationToken cancellationToken);
}
