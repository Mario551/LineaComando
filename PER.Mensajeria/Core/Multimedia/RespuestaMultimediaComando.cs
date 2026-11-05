namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Forma 2 de resultado multimedia: el host arma los mensajes y PER los envía tal
/// cual. La IA solo ve <see cref="ResumenParaIA"/>.
/// </summary>
public sealed class RespuestaMultimediaComando
{
    /// <summary>Resumen que se muestra a la IA en lugar de los mensajes.</summary>
    public string ResumenParaIA { get; set; } = string.Empty;

    /// <summary>Mensajes ya armados por el comando.</summary>
    public List<MensajeMultimediaComando> Mensajes { get; set; } = [];

    /// <summary>Valida los datos mínimos de la respuesta.</summary>
    public void Validar()
    {
        if (Mensajes is null)
        {
            throw new ArgumentException(
                "La lista de mensajes multimedia no puede ser nula.",
                nameof(Mensajes));
        }

        HashSet<string> identificadores = new(StringComparer.Ordinal);
        foreach (MensajeMultimediaComando? mensaje in Mensajes)
        {
            if (mensaje is null)
            {
                throw new ArgumentException(
                    "La lista de mensajes multimedia no puede contener mensajes nulos.",
                    nameof(Mensajes));
            }

            mensaje.Validar();

            if (mensaje.Elemento is not null
                && !identificadores.Add(mensaje.Elemento.Identificador))
            {
                throw new ArgumentException(
                    $"El identificador '{mensaje.Elemento.Identificador}' está repetido en la respuesta multimedia.",
                    nameof(Mensajes));
            }
        }
    }
}
