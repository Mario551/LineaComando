namespace PER.Mensajeria.Core.Multimedia;

/// <summary>El host decide cómo convertirla en URL al enviar.</summary>
public sealed class ReferenciaMultimedia
{
    /// <summary>Vacío: el proveedor predeterminado.</summary>
    public string? Proveedor { get; set; }

    public string Clave { get; set; } = string.Empty;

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
