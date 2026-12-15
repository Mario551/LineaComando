using PER.Mensajeria.Core.Comandos;

namespace PER.Mensajeria.Core.Multimedia;

/// <summary>Forma 1: la IA recibe los elementos y decide cuáles enviar.</summary>
public sealed class ResultadoMultimediaComando : IResultadoComandoContexto
{
    public string? Texto { get; set; }

    public DateTimeOffset? VigenteHasta { get; set; }

    public List<ElementoMultimedia> Elementos { get; set; } = [];

    public static ResultadoMultimediaComando DesdeElemento(
        ElementoMultimedia elemento,
        string? texto = null,
        DateTimeOffset? vigenteHasta = null)
    {
        ArgumentNullException.ThrowIfNull(elemento);
        return new ResultadoMultimediaComando
        {
            Texto = texto,
            VigenteHasta = vigenteHasta,
            Elementos = [elemento]
        };
    }

    public static ResultadoMultimediaComando DesdeElementos(
        IEnumerable<ElementoMultimedia> elementos,
        string? texto = null,
        DateTimeOffset? vigenteHasta = null)
    {
        ArgumentNullException.ThrowIfNull(elementos);
        return new ResultadoMultimediaComando
        {
            Texto = texto,
            VigenteHasta = vigenteHasta,
            Elementos = [.. elementos]
        };
    }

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
