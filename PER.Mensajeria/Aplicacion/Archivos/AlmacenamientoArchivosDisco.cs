namespace PER.Mensajeria.Aplicacion.Archivos;

/// <summary>
/// Implementacion opcional del almacenamiento en disco local. Guarda cada archivo en
/// una subcarpeta por fecha y usa nombres seguros que no escapan de la ruta base.
/// </summary>
public sealed class AlmacenamientoArchivosDisco : IAlmacenamientoArchivosMensajeria
{
    public const string NombreAlmacenamiento = "disco";

    private const int LongitudMaximaNombre = 180;

    private readonly string rutaBase;
    private readonly TimeProvider timeProvider;

    public AlmacenamientoArchivosDisco(string rutaBase)
        : this(rutaBase, TimeProvider.System)
    {
    }

    public AlmacenamientoArchivosDisco(string rutaBase, TimeProvider timeProvider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaBase);
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.rutaBase = Path.GetFullPath(rutaBase);
        this.timeProvider = timeProvider;
    }

    public string Nombre => NombreAlmacenamiento;

    public async Task<string> GuardarAsync(
        byte[] datos,
        string tipoContenido,
        string? nombreSugerido,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(datos);

        DateTimeOffset ahora = timeProvider.GetLocalNow();
        string subcarpeta = Path.Combine(
            ahora.ToString("yyyy"),
            ahora.ToString("MM"),
            ahora.ToString("dd"));
        string directorio = ResolverRuta(subcarpeta);
        Directory.CreateDirectory(directorio);

        string nombre = ConstruirNombreSeguro(nombreSugerido);
        string ruta = Path.Combine(directorio, nombre);
        await File.WriteAllBytesAsync(ruta, datos, cancellationToken);

        return Path.Combine(subcarpeta, nombre)
            .Replace(Path.DirectorySeparatorChar, '/');
    }

    public async Task<byte[]> ObtenerAsync(
        string ubicacion,
        CancellationToken cancellationToken)
    {
        string ruta = ResolverRuta(ubicacion);
        return await File.ReadAllBytesAsync(ruta, cancellationToken);
    }

    public Task EliminarAsync(string ubicacion, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string ruta = ResolverRuta(ubicacion);
        if (File.Exists(ruta))
        {
            File.Delete(ruta);
        }

        return Task.CompletedTask;
    }

    private string ResolverRuta(string ubicacionRelativa)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ubicacionRelativa);

        string relativa = ubicacionRelativa.Replace('/', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(relativa))
        {
            throw new InvalidOperationException(
                "La ubicacion del archivo debe ser relativa a la ruta base del almacenamiento.");
        }

        string ruta = Path.GetFullPath(Path.Combine(rutaBase, relativa));
        string prefijoBase = rutaBase.EndsWith(Path.DirectorySeparatorChar)
            ? rutaBase
            : rutaBase + Path.DirectorySeparatorChar;

        if (!ruta.StartsWith(prefijoBase, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "La ubicacion del archivo queda fuera de la ruta base del almacenamiento.");
        }

        return ruta;
    }

    private static string ConstruirNombreSeguro(string? nombreSugerido)
    {
        string nombre = string.IsNullOrWhiteSpace(nombreSugerido)
            ? "archivo"
            : nombreSugerido.Replace('\\', '/');

        int ultimaBarra = nombre.LastIndexOf('/');
        if (ultimaBarra >= 0)
        {
            nombre = nombre[(ultimaBarra + 1)..];
        }

        foreach (char caracterInvalido in Path.GetInvalidFileNameChars())
        {
            nombre = nombre.Replace(caracterInvalido, '_');
        }

        nombre = nombre.Trim().Trim('.');

        if (string.IsNullOrWhiteSpace(nombre))
        {
            nombre = "archivo";
        }

        if (nombre.Length > LongitudMaximaNombre)
        {
            string extension = Path.GetExtension(nombre);
            int longitudBase = Math.Max(1, LongitudMaximaNombre - extension.Length);
            nombre = nombre[..Math.Min(nombre.Length, longitudBase)] + extension;
        }

        return $"{Guid.NewGuid():N}_{nombre}";
    }
}
