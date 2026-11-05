using PER.Mensajeria.Aplicacion.Contexto;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

/// <summary>
/// Resultado de leer un elemento de <c>mensajes[]</c>: el mensaje o los errores
/// que lo invalidan.
/// </summary>
public sealed class ResultadoLecturaMensajeSaliente
{
    private static readonly string[] SinErrores = [];

    private ResultadoLecturaMensajeSaliente(
        MensajeSalienteContexto? mensaje,
        IReadOnlyList<string> errores)
    {
        Mensaje = mensaje;
        Errores = errores;
    }

    public MensajeSalienteContexto? Mensaje { get; }

    public IReadOnlyList<string> Errores { get; }

    public bool Exitoso => Mensaje is not null && Errores.Count == 0;

    public static ResultadoLecturaMensajeSaliente Valido(
        MensajeSalienteContexto mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        return new ResultadoLecturaMensajeSaliente(mensaje, SinErrores);
    }

    public static ResultadoLecturaMensajeSaliente Invalido(
        IEnumerable<string> errores)
    {
        ArgumentNullException.ThrowIfNull(errores);
        string[] lista = errores.ToArray();
        if (lista.Length == 0)
        {
            throw new ArgumentException(
                "Un resultado invalido debe contener al menos un error.",
                nameof(errores));
        }

        return new ResultadoLecturaMensajeSaliente(null, lista);
    }

    public static ResultadoLecturaMensajeSaliente Invalido(
        params string[] errores)
    {
        return Invalido((IEnumerable<string>)errores);
    }
}
