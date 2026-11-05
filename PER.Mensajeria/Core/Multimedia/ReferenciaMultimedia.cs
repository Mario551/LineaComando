namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Referencia opaca a un elemento multimedia. El comando devuelve la referencia;
/// el host decide cómo convertirla en una URL al enviarla.
/// </summary>
public sealed class ReferenciaMultimedia
{
    /// <summary>Proveedor que resuelve la referencia. Vacío significa el predeterminado.</summary>
    public string? Proveedor { get; set; }

    /// <summary>Clave de la referencia dentro del proveedor.</summary>
    public string Clave { get; set; } = string.Empty;

    /// <summary>Valida los datos mínimos de la referencia.</summary>
    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(Clave))
        {
            throw new ArgumentException(
                "La clave de la referencia multimedia no puede estar vacía.",
                nameof(Clave));
        }
    }
}
