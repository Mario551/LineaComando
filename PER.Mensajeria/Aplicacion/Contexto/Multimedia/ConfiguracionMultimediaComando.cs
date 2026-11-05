namespace PER.Mensajeria.Aplicacion.Contexto.Multimedia;

/// <summary>
/// Limites del resultado multimedia que devuelven los comandos y del uso que hace
/// la IA de esos elementos.
/// </summary>
public sealed class ConfiguracionMultimediaComando
{
    /// <summary>Maximo de elementos que puede devolver un comando en forma 1.</summary>
    public int MaximoElementosPorResultado { get; set; } = 20;

    /// <summary>Maximo de medios multimedia que puede pedir la IA en una respuesta.</summary>
    public int MaximoMediosPorRespuesta { get; set; } = 10;

    /// <summary>
    /// Indica si, al enviar, se comprueba la URL del medio antes de usarla.
    /// </summary>
    public bool VerificarUrlAntesDeEnviar { get; set; } = true;

    /// <summary>Valida que los limites sean positivos.</summary>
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
