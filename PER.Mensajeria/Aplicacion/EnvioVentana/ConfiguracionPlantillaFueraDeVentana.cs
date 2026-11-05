namespace PER.Mensajeria.Aplicacion.EnvioVentana;

/// <summary>
/// Datos de contexto que recibe la funcion que rellena los marcadores de una
/// plantilla de WhatsApp enviada fuera de la ventana de 24 h.
/// </summary>
/// <param name="NombreParticipante">
/// Nombre del participante cuando la conversacion lo conoce; en caso contrario,
/// <c>null</c>.
/// </param>
/// <param name="Telefono">Telefono del destinatario.</param>
/// <param name="TipoMensaje">Tipo del mensaje original que se queria enviar.</param>
/// <param name="Texto">Texto original recortado que se queria enviar.</param>
public sealed record ContextoPlantillaFueraDeVentana(
    string? NombreParticipante,
    string Telefono,
    string TipoMensaje,
    string Texto);

/// <summary>
/// Configuracion de la plantilla que se envia cuando la ventana de 24 h de
/// WhatsApp esta cerrada.
/// </summary>
/// <remarks>
/// <para>
/// La plantilla debe estar aprobada por Meta en la cuenta de Infobip que envia
/// los mensajes. WhatsApp solo entrega plantillas aprobadas fuera de la ventana
/// de conversacion.
/// </para>
/// <para>
/// Los marcadores del cuerpo no pueden contener saltos de linea: antes de
/// enviarlos se sustituyen por espacios y se recortan. La plantilla sirve para
/// reabrir la conversacion; cuando el cliente responda, la ventana se abre y la
/// IA podra enviar el resto de mensajes libres.
/// </para>
/// </remarks>
public sealed class ConfiguracionPlantillaFueraDeVentana
{
    /// <summary>Longitud maxima del texto original que recibe la funcion de marcadores.</summary>
    public const int LongitudMaximaTexto = 200;

    /// <summary>
    /// Nombre de la plantilla aprobada por Meta en la cuenta de Infobip.
    /// Obligatorio.
    /// </summary>
    public string NombrePlantilla { get; set; } = string.Empty;

    /// <summary>
    /// Codigo de idioma de la plantilla (por ejemplo, <c>es</c>). Obligatorio.
    /// </summary>
    public string Idioma { get; set; } = string.Empty;

    /// <summary>
    /// Funcion que devuelve los marcadores del cuerpo de la plantilla en orden.
    /// Por defecto no devuelve ninguno. Los valores se limpian de saltos de
    /// linea antes de enviarse.
    /// </summary>
    public Func<ContextoPlantillaFueraDeVentana, IReadOnlyList<string>> Marcadores
    { get; set; } = _ => [];

    /// <summary>
    /// Indica si hay una plantilla configurada. Sin nombre o sin idioma la
    /// plantilla no se considera configurada y el envio sigue bloqueandose.
    /// </summary>
    public bool Configurada =>
        !string.IsNullOrWhiteSpace(NombrePlantilla)
        && !string.IsNullOrWhiteSpace(Idioma);

    /// <summary>
    /// Valida que el nombre y el idioma de la plantilla no esten vacios.
    /// </summary>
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

    /// <summary>
    /// Obtiene los marcadores ya limpios para el contexto indicado.
    /// </summary>
    public IReadOnlyList<string> ObtenerMarcadores(
        ContextoPlantillaFueraDeVentana contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        IReadOnlyList<string>? valores = Marcadores?.Invoke(contexto);

        return valores is null
            ? []
            : valores.Select(LimpiarMarcador).ToList();
    }

    /// <summary>
    /// Quita los saltos de linea de un marcador, los sustituye por espacios y
    /// recorta los extremos de cada linea.
    /// </summary>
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
