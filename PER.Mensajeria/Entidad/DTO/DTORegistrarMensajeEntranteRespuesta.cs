namespace PER.Mensajeria.Entidad.DTO;

public class DTORegistrarMensajeEntranteRespuesta
{
    public long IDMensaje { get; set; }
    public long IDConversacion { get; set; }
    public long IDLineaConversacion { get; set; }

    /// <summary>null cuando el mensaje no se orquesta (por ejemplo, no soportado).</summary>
    public long? IDProcesamientoInternoMensaje { get; set; }

    public long? IDNotificacionAdministrador { get; set; }

    public bool Registrado { get; set; }
}
