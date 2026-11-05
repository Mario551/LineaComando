namespace PER.Mensajeria.Aplicacion.Archivos;

/// <summary>
/// Configuracion de la preparacion de los archivos entrantes: reintentos de descarga,
/// espera entre intentos y tamano maximo admitido.
/// </summary>
public class ConfiguracionPreparacionArchivos
{
    public const int MaximoIntentosPorDefecto = 3;

    public static readonly TimeSpan EsperaReintentoPorDefecto = TimeSpan.FromSeconds(2);

    public const long TamanoMaximoBytesPorDefecto = 25 * 1024 * 1024;

    public int MaximoIntentos { get; set; } = MaximoIntentosPorDefecto;

    public TimeSpan EsperaReintento { get; set; } = EsperaReintentoPorDefecto;

    public long TamanoMaximoBytes { get; set; } = TamanoMaximoBytesPorDefecto;

    public void Validar()
    {
        if (MaximoIntentos <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaximoIntentos),
                "El maximo de intentos de preparacion debe ser mayor que cero.");
        }

        if (EsperaReintento <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(EsperaReintento),
                "La espera entre reintentos de preparacion debe ser mayor que cero.");
        }

        if (TamanoMaximoBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(TamanoMaximoBytes),
                "El tamano maximo de archivo debe ser mayor que cero.");
        }
    }
}
