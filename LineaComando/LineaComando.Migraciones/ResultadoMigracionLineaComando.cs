namespace PER.Comandos.LineaComandos.Migraciones;

/// <summary>
/// Resultado de una ejecución del <see cref="MigradorLineaComando"/>.
/// </summary>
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

    /// <summary>Indica si DbUp terminó sin errores.</summary>
    public bool Exitoso { get; }

    /// <summary>Nombres de los scripts aplicados en esta ejecución (no los ya aplicados antes).</summary>
    public IReadOnlyList<string> ScriptsEjecutados { get; }

    /// <summary>Script que falló, si la ejecución no fue satisfactoria.</summary>
    public string? ScriptFallido { get; }

    /// <summary>Excepción devuelta por DbUp, si la hubo.</summary>
    public Exception? Error { get; }
}
