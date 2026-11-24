using System.Diagnostics;

namespace MigracionesE2ETest;

internal sealed record ResultadoProceso(int CodigoSalida, string Salida, string Error);

internal static class ProcesoExterno
{
    /// <summary>
    /// Ejecuta un proceso capturando stdout y stderr. Si se supera el límite se mata el
    /// árbol de procesos y se lanza <see cref="TimeoutException"/>.
    /// </summary>
    public static async Task<ResultadoProceso> EjecutarAsync(
        string archivo,
        IReadOnlyList<string> argumentos,
        string directorioTrabajo,
        TimeSpan limite,
        CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, string>? entorno = null)
    {
        ProcessStartInfo inicio = new()
        {
            FileName = archivo,
            WorkingDirectory = directorioTrabajo,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        foreach (string argumento in argumentos)
        {
            inicio.ArgumentList.Add(argumento);
        }

        // El proceso hijo (generar-migradores.sh -> dotnet ef bundle) no debe heredar las
        // variables de MSBuild que pone `dotnet test`: con ellas la compilacion anidada se
        // queda esperando indefinidamente. Tampoco debe reutilizar nodos de MSBuild.
        foreach (string variable in inicio.Environment.Keys
            .Where(clave => clave.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase))
            .ToList())
        {
            inicio.Environment.Remove(variable);
        }

        foreach ((string clave, string valor) in entorno ?? new Dictionary<string, string>())
        {
            inicio.Environment[clave] = valor;
        }

        inicio.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        inicio.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";

        using Process proceso = new() { StartInfo = inicio };

        if (!proceso.Start())
        {
            throw new InvalidOperationException($"No se pudo iniciar el proceso '{archivo}'.");
        }

        proceso.StandardInput.Close();
        Task<string> salidaTask = proceso.StandardOutput.ReadToEndAsync();
        Task<string> errorTask = proceso.StandardError.ReadToEndAsync();

        using CancellationTokenSource limiteCts = new(limite);
        using CancellationTokenSource enlace = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            limiteCts.Token);

        try
        {
            await proceso.WaitForExitAsync(enlace.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            Matar(proceso);
            throw new TimeoutException(
                $"El proceso '{Path.GetFileName(archivo)}' superó el límite de {limite}.");
        }
        catch (OperationCanceledException)
        {
            Matar(proceso);
            throw;
        }

        string salida = await salidaTask;
        string error = await errorTask;
        return new ResultadoProceso(proceso.ExitCode, salida, error);
    }

    private static void Matar(Process proceso)
    {
        try
        {
            if (!proceso.HasExited)
            {
                proceso.Kill(entireProcessTree: true);
                proceso.WaitForExit(TimeSpan.FromSeconds(30));
            }
        }
        catch
        {
            // El proceso pudo terminar justo antes de matarlo.
        }
    }
}
