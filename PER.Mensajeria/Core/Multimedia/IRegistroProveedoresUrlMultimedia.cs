namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Registro de los proveedores de URL multimedia que el host dio de alta en el
/// builder. La misma implementacion de <see cref="IProveedorUrlMultimedia"/> puede
/// registrarse con varios nombres.
/// </summary>
public interface IRegistroProveedoresUrlMultimedia
{
    /// <summary>Nombres registrados, en el orden en que se dieron de alta.</summary>
    IReadOnlyCollection<string> Nombres { get; }

    /// <summary>
    /// Nombre del proveedor predeterminado, o <c>null</c> si hay varios y ninguno
    /// se marco como predeterminado.
    /// </summary>
    string? Predeterminado { get; }

    /// <summary>Indica si existe un proveedor con el nombre indicado.</summary>
    bool Existe(string? nombre);
}
