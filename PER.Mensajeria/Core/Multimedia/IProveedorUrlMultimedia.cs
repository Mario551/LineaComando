namespace PER.Mensajeria.Core.Multimedia;

/// <summary>Lo registra el host con un nombre en el builder.</summary>
public interface IProveedorUrlMultimedia
{
    /// <summary>Si no está disponible debe explicar el motivo en UrlMultimedia.Motivo.</summary>
    Task<UrlMultimedia> ObtenerUrlAsync(
        ReferenciaMultimedia referencia,
        CancellationToken cancellationToken);
}
