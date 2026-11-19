namespace PER.Mensajeria.Aplicacion.Notificacion;

public sealed class ConfiguracionNotificacionAdministrador
{
    public int MaximoIntentos { get; set; } = 5;

    public TimeSpan EsperaReintento { get; set; } = TimeSpan.FromSeconds(5);

    public TimeSpan IntervaloSondeo { get; set; } = TimeSpan.FromSeconds(5);

    public int TamanoLote { get; set; } = 50;

    public void Validar()
    {
        if (MaximoIntentos <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaximoIntentos),
                MaximoIntentos,
                "El maximo de intentos debe ser mayor que cero.");
        }

        if (EsperaReintento <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(EsperaReintento),
                EsperaReintento,
                "La espera entre reintentos debe ser mayor que cero.");
        }

        if (IntervaloSondeo <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(IntervaloSondeo),
                IntervaloSondeo,
                "El intervalo de sondeo debe ser mayor que cero.");
        }

        if (TamanoLote <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(TamanoLote),
                TamanoLote,
                "El tamano del lote debe ser mayor que cero.");
        }
    }
}
