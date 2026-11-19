namespace PER.Mensajeria.Aplicacion.Contexto.Multimedia;

public sealed class ConfiguracionMultimediaComando
{
    /// <summary>Maximo de elementos que puede devolver un comando en forma 1.</summary>
    public int MaximoElementosPorResultado { get; set; } = 20;

    public int MaximoMediosPorRespuesta { get; set; } = 10;

    public bool VerificarUrlAntesDeEnviar { get; set; } = true;

    public void Validar()
    {
        if (MaximoElementosPorResultado <= 0)
        {
            throw new ArgumentException(
                "MaximoElementosPorResultado debe ser mayor que cero.",
                nameof(MaximoElementosPorResultado));
        }

        if (MaximoMediosPorRespuesta <= 0)
        {
            throw new ArgumentException(
                "MaximoMediosPorRespuesta debe ser mayor que cero.",
                nameof(MaximoMediosPorRespuesta));
        }
    }
}
