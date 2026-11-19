namespace PER.Mensajeria.Core.Multimedia;

/// <summary>La misma implementación puede registrarse con varios nombres.</summary>
public interface IRegistroProveedoresUrlMultimedia
{
    IReadOnlyCollection<string> Nombres { get; }

    /// <summary>null si hay varios y ninguno es predeterminado.</summary>
    string? Predeterminado { get; }

    bool Existe(string? nombre);
}
