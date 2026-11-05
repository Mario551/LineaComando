using PER.Mensajeria.Core.Multimedia;

namespace PER.Mensajeria.Aplicacion.Contexto;

public class ResultadoComandoContexto
{
    public bool Exitoso { get; set; }
    public string? Resultado { get; set; }
    public string? Error { get; set; }

    /// <summary>
    /// Resultado multimedia de forma 1 (la IA elige los elementos), si el comando
    /// devolvio uno.
    /// </summary>
    public ResultadoMultimediaComando? Multimedia { get; set; }

    /// <summary>
    /// Respuesta multimedia de forma 2 (mensajes ya armados), si el comando
    /// devolvio una.
    /// </summary>
    public RespuestaMultimediaComando? RespuestaMultimedia { get; set; }

    public static ResultadoComandoContexto Exito(string resultado)
    {
        return new ResultadoComandoContexto
        {
            Exitoso = true,
            Resultado = resultado
        };
    }

    public static ResultadoComandoContexto ExitoMultimedia(
        ResultadoMultimediaComando multimedia,
        string resultado)
    {
        ArgumentNullException.ThrowIfNull(multimedia);

        return new ResultadoComandoContexto
        {
            Exitoso = true,
            Resultado = resultado,
            Multimedia = multimedia
        };
    }

    public static ResultadoComandoContexto ExitoRespuestaMultimedia(
        RespuestaMultimediaComando respuesta,
        string resultado)
    {
        ArgumentNullException.ThrowIfNull(respuesta);

        return new ResultadoComandoContexto
        {
            Exitoso = true,
            Resultado = resultado,
            RespuestaMultimedia = respuesta
        };
    }

    public static ResultadoComandoContexto Fallo(string error)
    {
        return new ResultadoComandoContexto
        {
            Exitoso = false,
            Error = error
        };
    }
}
