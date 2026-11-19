namespace PER.Mensajeria.Entidad.DTO;

public class DTOEnvioMensajePendiente
{
    public long IDEnvioMensaje { get; set; }
    public string Canal { get; set; } = string.Empty;
    public string Cuenta { get; set; } = string.Empty;
    public string TipoDestinatario { get; set; } = string.Empty;
    public string IdentificadorDestinatario { get; set; } = string.Empty;

    public string? NombreParticipante { get; set; }

    /// <summary>null: el adaptador usa el tipo del mensaje original.</summary>
    public DTOPlantillaMensajeSaliente? Plantilla { get; set; }

    public DTOMensajeSaliente Mensaje { get; set; } = new();
}
