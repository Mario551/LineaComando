namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Forma 1 de resultado multimedia: la IA recibe los elementos y decide cuáles
/// enviar. La salida de un comando puede ser directamente este objeto.
/// </summary>
public sealed class ResultadoMultimediaComando
{
    /// <summary>Texto que acompaña al resultado, si lo hay.</summary>
    public string? Texto { get; set; }

    /// <summary>Momento hasta el que el resultado se considera vigente.</summary>
    public DateTimeOffset? VigenteHasta { get; set; }

    /// <summary>Elementos que la IA puede elegir.</summary>
    public List<ElementoMultimedia> Elementos { get; set; } = [];

    /// <summary>Valida los datos mínimos del resultado.</summary>
    public void Validar()
    {
        if (Elementos is null)
        {
            throw new ArgumentException(
                "La lista de elementos multimedia no puede ser nula.",
                nameof(Elementos));
        }

        HashSet<string> identificadores = new(StringComparer.Ordinal);
        foreach (ElementoMultimedia? elemento in Elementos)
        {
            if (elemento is null)
            {
                throw new ArgumentException(
                    "La lista de elementos multimedia no puede contener elementos nulos.",
                    nameof(Elementos));
            }

            elemento.Validar();

            if (!identificadores.Add(elemento.Identificador))
            {
                throw new ArgumentException(
                    $"El identificador '{elemento.Identificador}' está repetido en el resultado multimedia.",
                    nameof(Elementos));
            }
        }
    }
}
