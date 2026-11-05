namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Un mensaje de la forma 2 de resultado multimedia. O lleva texto o lleva un
/// elemento, nunca ambos.
/// </summary>
public sealed class MensajeMultimediaComando
{
    /// <summary>Texto del mensaje.</summary>
    public string? Texto { get; set; }

    /// <summary>Elemento multimedia del mensaje.</summary>
    public ElementoMultimedia? Elemento { get; set; }

    /// <summary>Valida los datos mínimos del mensaje.</summary>
    public void Validar()
    {
        if (Elemento is null)
        {
            return;
        }

        Elemento.Validar();
    }
}
