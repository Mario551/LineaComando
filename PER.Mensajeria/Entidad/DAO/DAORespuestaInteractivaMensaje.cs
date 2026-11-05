namespace PER.Mensajeria.Entidad.DAO;

public class DAORespuestaInteractivaMensaje
{
    public long ID { get; set; }
    public long IDMensaje { get; set; }
    public long? IDOpcionMensaje { get; set; }
    public string IdentificadorOpcion { get; set; } = string.Empty;
    public string? TituloOpcion { get; set; }
    public string? DescripcionOpcion { get; set; }
}
