using PER.Mensajeria.Aplicacion.Contexto;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

/// <summary>
/// Resultado de leer la respuesta terminal completa: los mensajes validos en el
/// orden recibido y los errores de los elementos invalidos.
/// </summary>
public sealed class ResultadoLecturaMensajesSalientes
{
    public ResultadoLecturaMensajesSalientes(
        IReadOnlyList<MensajeSalienteContexto> mensajes,
        IReadOnlyList<string> errores)
    {
        ArgumentNullException.ThrowIfNull(mensajes);
        ArgumentNullException.ThrowIfNull(errores);
        Mensajes = mensajes;
        Errores = errores;
    }

    public IReadOnlyList<MensajeSalienteContexto> Mensajes { get; }

    public IReadOnlyList<string> Errores { get; }

    public bool Exitoso => Errores.Count == 0;
}
