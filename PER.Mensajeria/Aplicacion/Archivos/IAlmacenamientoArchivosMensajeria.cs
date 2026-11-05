namespace PER.Mensajeria.Aplicacion.Archivos;

/// <summary>
/// Almacenamiento de los archivos de mensajeria. El host puede registrar su propia
/// implementacion; PER trae una opcional en disco local. Como maximo se registra una.
/// </summary>
public interface IAlmacenamientoArchivosMensajeria
{
    /// <summary>Nombre que se persiste en <c>proveedor_almacenamiento</c>.</summary>
    string Nombre { get; }

    /// <summary>Guarda el contenido y devuelve la ubicacion con la que recuperarlo.</summary>
    Task<string> GuardarAsync(
        byte[] datos,
        string tipoContenido,
        string? nombreSugerido,
        CancellationToken cancellationToken);

    /// <summary>Devuelve el contenido guardado en la ubicacion indicada.</summary>
    Task<byte[]> ObtenerAsync(string ubicacion, CancellationToken cancellationToken);

    /// <summary>Elimina el contenido guardado en la ubicacion indicada.</summary>
    Task EliminarAsync(string ubicacion, CancellationToken cancellationToken);
}
