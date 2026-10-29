namespace MigracionesE2ETest;

/// <summary>Carpeta temporal propia de una prueba, borrada al terminar.</summary>
internal sealed class DirectorioTemporalE2E : IDisposable
{
    public string Ruta { get; } =
        Directory.CreateTempSubdirectory("per_e2e_migraciones_").FullName;

    public string Escribir(string nombre, string contenido)
    {
        string ruta = Path.Combine(Ruta, nombre);
        File.WriteAllText(ruta, contenido);
        return ruta;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Ruta))
            {
                Directory.Delete(Ruta, recursive: true);
            }
        }
        catch
        {
            // La limpieza no debe ocultar el resultado de la prueba.
        }
    }
}
