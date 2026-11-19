namespace PER.Mensajeria.Entidad.DTO;

public class DTOPlantillaMensajeSaliente
{
    public string NombrePlantilla { get; set; } = string.Empty;

    public string Idioma { get; set; } = string.Empty;

    public IReadOnlyList<string> Marcadores { get; set; } = [];
}
