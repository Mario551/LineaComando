namespace PER.Mensajeria.Aplicacion.Notificacion;

/// <summary>
/// Configuracion del worker que entrega las notificaciones al administrador.
/// </summary>
public sealed class ConfiguracionNotificacionAdministrador
{
    /// <summary>Cantidad maxima de intentos antes de marcar una notificacion como fallida.</summary>
    public int MaximoIntentos { get; set; } = 5;

    /// <summary>Espera antes de volver a intentar una notificacion que fallo.</summary>
    public TimeSpan EsperaReintento { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Intervalo entre sondeos cuando no hay notificaciones pendientes.</summary>
    public TimeSpan IntervaloSondeo { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Cantidad maxima de notificaciones que se toman en cada ciclo.</summary>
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
