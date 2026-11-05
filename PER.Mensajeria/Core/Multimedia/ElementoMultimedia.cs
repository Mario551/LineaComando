namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Elemento multimedia devuelto por un comando. El identificador es único dentro
/// del resultado y es el que usa la IA para elegir el elemento.
/// </summary>
public sealed class ElementoMultimedia
{
    /// <summary>Identificador único dentro del resultado.</summary>
    public string Identificador { get; set; } = string.Empty;

    /// <summary>Tipo de contenido del elemento.</summary>
    public TipoContenidoMultimedia TipoContenido { get; set; } = null!;

    /// <summary>Referencia opaca que el host convierte en URL al enviar.</summary>
    public ReferenciaMultimedia Referencia { get; set; } = new();

    /// <summary>Nombre sugerido para el archivo.</summary>
    public string? NombreArchivo { get; set; }

    /// <summary>Tamaño del archivo en bytes, si se conoce.</summary>
    public long? TamanoBytes { get; set; }

    /// <summary>Descripción que se muestra a la IA.</summary>
    public string? Descripcion { get; set; }

    /// <summary>Texto fijo que el host quiere enviar junto al elemento.</summary>
    public string? Pie { get; set; }

    /// <summary>Valida los datos mínimos del elemento.</summary>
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
