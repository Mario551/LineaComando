namespace PER.Mensajeria.Core.Multimedia;

/// <summary>Forma 2: lleva texto o un elemento, nunca ambos.</summary>
public sealed class MensajeMultimediaComando
{
    public string? Texto { get; set; }

    public ElementoMultimedia? Elemento { get; set; }

    public void Validar()
    {
        if (Elemento is null)
        {
            return;
        }

        Elemento.Validar();
    }
}
