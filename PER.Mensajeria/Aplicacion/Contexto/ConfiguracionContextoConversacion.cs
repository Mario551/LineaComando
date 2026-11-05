namespace PER.Mensajeria.Aplicacion.Contexto;

public class ConfiguracionContextoConversacion
{
    public int MaximoIteraciones { get; set; } = 5;

    public void Validar()
    {
        if (MaximoIteraciones < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaximoIteraciones),
                MaximoIteraciones,
                "El maximo de iteraciones debe ser mayor que cero.");
        }
    }
}
