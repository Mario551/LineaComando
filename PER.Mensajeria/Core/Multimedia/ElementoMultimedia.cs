namespace PER.Mensajeria.Core.Multimedia;

/// <summary>La IA elige el elemento por su Identificador, único dentro del resultado.</summary>
public sealed class ElementoMultimedia
{
    public string Identificador { get; set; } = string.Empty;

    public TipoContenidoMultimedia TipoContenido { get; set; } = null!;

    /// <summary>Referencia opaca que el host convierte en URL al enviar.</summary>
    public ReferenciaMultimedia Referencia { get; set; } = new();

    public string? NombreArchivo { get; set; }

    public long? TamanoBytes { get; set; }

    /// <summary>Se muestra a la IA.</summary>
    public string? Descripcion { get; set; }

    /// <summary>Texto fijo del host que acompaña al elemento.</summary>
    public string? Pie { get; set; }

    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(Identificador))
        {
            throw new ArgumentException(
                "El identificador del elemento multimedia no puede estar vacío.",
                nameof(Identificador));
        }

        if (TipoContenido is null)
        {
            throw new ArgumentException(
                $"El elemento multimedia '{Identificador}' debe indicar un tipo de contenido.",
                nameof(TipoContenido));
        }

        if (Referencia is null)
        {
            throw new ArgumentException(
                $"El elemento multimedia '{Identificador}' debe indicar una referencia.",
                nameof(Referencia));
        }

        Referencia.Validar();
    }
}
