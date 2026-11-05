namespace PER.Mensajeria.Aplicacion.Contexto.VerArchivoContexto;

/// <summary>
/// Recupera un adjunto guardado de la conversacion actual para volver a
/// enviarlo a la IA durante el resto del turno.
/// </summary>
public interface IVerArchivoContextoAplicacion
{
    Task<ResultadoVerArchivoContexto> EjecutarAsync(
        SolicitudContextoConversacion solicitud,
        long idArchivoMensaje,
        CancellationToken cancellationToken);
}
