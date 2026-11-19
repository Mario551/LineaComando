namespace PER.Mensajeria.Aplicacion.EnvioVentana;

public sealed record ContextoPlantillaFueraDeVentana(
    string? NombreParticipante,
    string Telefono,
    string TipoMensaje,
    string Texto);

/// <summary>La plantilla debe estar aprobada por Meta en la cuenta de Infobip.</summary>
public sealed class ConfiguracionPlantillaFueraDeVentana
{
    public const int LongitudMaximaTexto = 200;

    public string NombrePlantilla { get; set; } = string.Empty;

    /// <summary>Código de idioma, por ejemplo "es".</summary>
    public string Idioma { get; set; } = string.Empty;

    /// <summary>Valores en orden; se limpian de saltos de línea antes de enviarse.</summary>
    public Func<ContextoPlantillaFueraDeVentana, IReadOnlyList<string>> Marcadores
    { get; set; } = _ => [];

    /// <summary>Sin nombre o idioma el envío sigue bloqueándose.</summary>
    public bool Configurada =>
        !string.IsNullOrWhiteSpace(NombrePlantilla)
        && !string.IsNullOrWhiteSpace(Idioma);

    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(NombrePlantilla))
        {
            throw new ArgumentException(
                "El nombre de la plantilla fuera de la ventana es obligatorio.",
                nameof(NombrePlantilla));
        }

        if (string.IsNullOrWhiteSpace(Idioma))
        {
            throw new ArgumentException(
                "El idioma de la plantilla fuera de la ventana es obligatorio.",
                nameof(Idioma));
        }
    }

    public IReadOnlyList<string> ObtenerMarcadores(
        ContextoPlantillaFueraDeVentana contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        IReadOnlyList<string>? valores = Marcadores?.Invoke(contexto);

        return valores is null
            ? []
            : valores.Select(LimpiarMarcador).ToList();
    }

    public static string LimpiarMarcador(string? marcador)
    {
        if (string.IsNullOrWhiteSpace(marcador))
        {
            return string.Empty;
        }

        return string.Join(
            ' ',
            marcador.Split(
                ['\r', '\n'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}
