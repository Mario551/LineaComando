namespace PER.Mensajeria.Core.Multimedia;

/// <summary>Forma 2: el host arma los mensajes y PER los envía tal cual; la IA solo ve ResumenParaIA.</summary>
public sealed class RespuestaMultimediaComando
{
    public string ResumenParaIA { get; set; } = string.Empty;

    public List<MensajeMultimediaComando> Mensajes { get; set; } = [];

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
