namespace PER.Mensajeria.Entidad.DTO;

public class DTORegistrarMensajeEntranteRespuesta
{
    public long IDMensaje { get; set; }
    public long IDConversacion { get; set; }
    public long IDLineaConversacion { get; set; }

    /// <summary>
    /// Procesamiento que debe orquestar el mensaje. Es <c>null</c> cuando el mensaje
    /// no se orquesta, por ejemplo un mensaje no soportado.
    /// </summary>
    public long? IDProcesamientoInternoMensaje { get; set; }

    /// <summary>
    /// Notificacion al administrador registrada junto con el mensaje, si la hubo.
    /// </summary>
    public long? IDNotificacionAdministrador { get; set; }

    public bool Registrado { get; set; }
}
