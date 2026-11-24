namespace MigracionesE2ETest;

internal static class MigrarSh
{
    /// <summary>Ejecuta el migrar.sh generado con un límite amplio.</summary>
    public static Task<ResultadoProceso> EjecutarAsync(
        MigradoresGenerados migradores,
        IReadOnlyList<string> argumentos,
        string directorioTrabajo,
        TimeSpan? limite = null,
        IReadOnlyDictionary<string, string>? entorno = null)
    {
        List<string> todos = [migradores.RutaMigrar];
        todos.AddRange(argumentos);

        return ProcesoExterno.EjecutarAsync(
            "/bin/bash",
            todos,
            directorioTrabajo,
            limite ?? TimeSpan.FromMinutes(10),
            entorno: entorno);
    }
}
