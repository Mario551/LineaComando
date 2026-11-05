namespace PER.Mensajeria.Aplicacion.Contexto;

public class ConfiguracionContextoConversacion
{
    public int MaximoIteraciones { get; set; } = 5;

    /// <summary>
    /// Tamano maximo del contenido de un archivo que se vuelve a enviar a la IA
    /// con la accion <c>ver_archivo</c>.
    /// </summary>
    public long TamanoMaximoBytesIA { get; set; } =
        SeleccionAdjuntosEntradaIA.TamanoMaximoBytesPorDefecto;

    public void Validar()
    {
        if (MaximoIteraciones < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaximoIteraciones),
                MaximoIteraciones,
                "El maximo de iteraciones debe ser mayor que cero.");
        }

        if (TamanoMaximoBytesIA <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(TamanoMaximoBytesIA),
                TamanoMaximoBytesIA,
                "El tamano maximo de archivo para la IA debe ser mayor que cero.");
        }
    }
}
