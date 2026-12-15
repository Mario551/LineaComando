namespace PER.Mensajeria.Core.Comandos;

public sealed class ResultadoTextoComando : IResultadoComandoContexto
{
    public ResultadoTextoComando(string texto)
    {
        Texto = texto ?? string.Empty;
    }

    public string Texto { get; }
}
