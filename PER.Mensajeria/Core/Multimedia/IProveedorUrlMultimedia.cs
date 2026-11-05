namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Proveedor que convierte una referencia opaca de un comando multimedia en una
/// URL utilizable al enviar. El host registra uno o varios con un nombre en el
/// builder; la obtencion de la URL y el envio son responsabilidad del host.
/// </summary>
public interface IProveedorUrlMultimedia
{
    /// <summary>
    /// Obtiene la URL de la referencia indicada. Un resultado no disponible debe
    /// explicar el motivo en <see cref="UrlMultimedia.Motivo"/>.
    /// </summary>
    Task<UrlMultimedia> ObtenerUrlAsync(
        ReferenciaMultimedia referencia,
        CancellationToken cancellationToken);
}
