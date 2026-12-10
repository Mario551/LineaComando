namespace PER.Mensajeria.Core.Multimedia;

public sealed class ReferenciaMultimedia
{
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
