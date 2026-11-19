namespace PER.Comandos.LineaComandos.Migraciones;

public sealed class ResultadoMigracionLineaComando
{
    public ResultadoMigracionLineaComando(
        bool exitoso,
        IReadOnlyList<string> scriptsEjecutados,
        string? scriptFallido = null,
        Exception? error = null)
    {
        Exitoso = exitoso;
        ScriptsEjecutados = scriptsEjecutados;
        ScriptFallido = scriptFallido;
        Error = error;
    }

    public bool Exitoso { get; }

    /// <summary>Solo los aplicados en esta ejecución.</summary>
    public IReadOnlyList<string> ScriptsEjecutados { get; }

    public string? ScriptFallido { get; }

    public Exception? Error { get; }
}
