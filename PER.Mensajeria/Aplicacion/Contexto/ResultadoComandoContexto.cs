using PER.Mensajeria.Core.Comandos;

namespace PER.Mensajeria.Aplicacion.Contexto;

public sealed class ResultadoComandoContexto
{
    public bool Exitoso { get; init; }
    public IResultadoComandoContexto? Datos { get; init; }
    public string? Error { get; init; }

    public static ResultadoComandoContexto Exito(IResultadoComandoContexto datos)
    {
        ArgumentNullException.ThrowIfNull(datos);

        return new ResultadoComandoContexto
        {
            Exitoso = true,
            Datos = datos
        };
    }

    public static ResultadoComandoContexto ExitoTexto(string texto)
    {
        return Exito(new ResultadoTextoComando(texto));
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
