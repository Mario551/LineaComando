namespace PER.Mensajeria.Aplicacion.Contexto.Multimedia;

public sealed class ResultadoValidacionSalidasContexto
{
    private static readonly string[] SinErrores = [];

    private ResultadoValidacionSalidasContexto(
        IReadOnlyList<MensajeSalienteContexto> mensajes,
        IReadOnlyList<string> errores)
    {
        Mensajes = mensajes;
        Errores = errores;
    }

    public IReadOnlyList<MensajeSalienteContexto> Mensajes { get; }

    public IReadOnlyList<string> Errores { get; }

    public bool Exitoso => Errores.Count == 0;

    public static ResultadoValidacionSalidasContexto Valido(
        IReadOnlyList<MensajeSalienteContexto> mensajes)
    {
        ArgumentNullException.ThrowIfNull(mensajes);
        return new ResultadoValidacionSalidasContexto(mensajes, SinErrores);
    }

    public static ResultadoValidacionSalidasContexto Invalido(
        IReadOnlyList<MensajeSalienteContexto> mensajes,
        IEnumerable<string> errores)
    {
        ArgumentNullException.ThrowIfNull(mensajes);
        ArgumentNullException.ThrowIfNull(errores);

        string[] lista = errores.ToArray();
        if (lista.Length == 0)
        {
            throw new ArgumentException(
                "Un resultado de validacion invalido debe contener al menos un error.",
                nameof(errores));
        }

        return new ResultadoValidacionSalidasContexto(mensajes, lista);
    }
}
