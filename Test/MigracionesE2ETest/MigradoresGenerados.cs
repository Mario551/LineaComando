namespace MigracionesE2ETest;

/// <summary>
/// Genera una vez por clase los migradores (herramienta, bundles y migrar.sh) en una
/// carpeta temporal única y la elimina al terminar. Es una fixture de binarios: las
/// pruebas solo leen de esa carpeta, por lo que se puede compartir.
/// </summary>
public sealed class MigradoresGenerados : IAsyncLifetime
{
    private static readonly TimeSpan LimiteGeneracion = TimeSpan.FromMinutes(20);

    public string Directorio { get; private set; } = string.Empty;

    public string RutaMigrar => Path.Combine(Directorio, "migrar.sh");

    public string? ErrorGeneracion { get; private set; }

    public async ValueTask InitializeAsync()
    {
        string raizRepo = LocalizarRaizRepo();
        Directorio = Path.Combine(
            Path.GetTempPath(),
            $"per_migradores_e2e_{Guid.NewGuid():N}");

        try
        {
            ResultadoProceso resultado = await ProcesoExterno.EjecutarAsync(
                "/bin/bash",
                [
                    Path.Combine(raizRepo, "scripts", "generar-migradores.sh"),
                    "--salida",
                    Directorio
                ],
                raizRepo,
                LimiteGeneracion);

            if (resultado.CodigoSalida != 0)
            {
                ErrorGeneracion =
                    $"La generación de migradores falló (código {resultado.CodigoSalida})."
                    + Environment.NewLine
                    + "STDOUT:"
                    + Environment.NewLine
                    + resultado.Salida
                    + Environment.NewLine
                    + "STDERR:"
                    + Environment.NewLine
                    + resultado.Error;
            }
        }
        catch (Exception excepcion)
        {
            ErrorGeneracion = $"No se pudo generar los migradores: {excepcion}";
        }
    }

    public ValueTask DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(Directorio))
        {
            return ValueTask.CompletedTask;
        }

        try
        {
            if (Directory.Exists(Directorio))
            {
                Directory.Delete(Directorio, recursive: true);
            }
        }
        catch
        {
            // La limpieza no debe ocultar el resultado de la prueba.
        }

        return ValueTask.CompletedTask;
    }

    public void ExigirGeneracion()
    {
        if (ErrorGeneracion is not null)
        {
            Assert.Fail(ErrorGeneracion);
        }

        Assert.True(
            File.Exists(RutaMigrar),
            $"La generación de migradores no dejó {RutaMigrar}.");
    }

    private static string LocalizarRaizRepo()
    {
        string[] inicios =
        [
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory()
        ];

        foreach (string inicio in inicios)
        {
            DirectoryInfo? actual = new(inicio);

            while (actual is not null)
            {
                if (File.Exists(Path.Combine(actual.FullName, "scripts", "migrar.sh")))
                {
                    return actual.FullName;
                }

                actual = actual.Parent;
            }
        }

        throw new InvalidOperationException(
            "No se encontró la raíz del repositorio: falta scripts/migrar.sh al subir "
            + "desde el directorio de la prueba.");
    }
}
