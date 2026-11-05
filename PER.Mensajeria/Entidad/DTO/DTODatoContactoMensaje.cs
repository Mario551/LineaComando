namespace PER.Mensajeria.Entidad.DTO;

public class DTODatoContactoMensaje
{
    public string Tipo { get; set; } = string.Empty;
    public int Orden { get; set; }
    public string? Etiqueta { get; set; }
    public string Valor { get; set; } = string.Empty;
    public string? IdentificadorWhatsApp { get; set; }
}
