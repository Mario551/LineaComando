namespace PER.Mensajeria.Entidad.DTO;

/// <summary>
/// Datos de la plantilla de WhatsApp que sustituye al mensaje original cuando la
/// ventana de 24 h esta cerrada.
/// </summary>
public class DTOPlantillaMensajeSaliente
{
    /// <summary>Nombre de la plantilla aprobada por Meta en la cuenta de Infobip.</summary>
    public string NombrePlantilla { get; set; } = string.Empty;

    /// <summary>Codigo de idioma de la plantilla, por ejemplo <c>es</c>.</summary>
    public string Idioma { get; set; } = string.Empty;

    /// <summary>Marcadores del cuerpo de la plantilla, en orden.</summary>
    public IReadOnlyList<string> Marcadores { get; set; } = [];
}
