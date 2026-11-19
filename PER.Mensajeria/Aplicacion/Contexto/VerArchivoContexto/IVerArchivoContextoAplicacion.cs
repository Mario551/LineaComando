namespace PER.Mensajeria.Aplicacion.Contexto.VerArchivoContexto;

public interface IVerArchivoContextoAplicacion
{
    Task<ResultadoVerArchivoContexto> EjecutarAsync(
        SolicitudContextoConversacion solicitud,
        long idArchivoMensaje,
        CancellationToken cancellationToken);
}
