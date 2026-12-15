using PER.Mensajeria.Entidad.DTO.IntencionOpenCode;

namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;

public interface IOpenCodeCliente
{
    Task<ResultadoOpenCodeCliente<DTOOpenCodeSesion>> CrearSesionAsync(
        DTOOpenCodeCrearSesionSolicitud solicitud,
        CancellationToken cancellationToken);

    Task<ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>> EnviarMensajeAsync(
        string idSesion,
        DTOOpenCodeMensajeSolicitud solicitud,
        CancellationToken cancellationToken);

    Task<ResultadoOpenCodeCliente<bool>> AbortarSesionAsync(
        string idSesion,
        CancellationToken cancellationToken);

    Task<ResultadoOpenCodeCliente<bool>> EliminarSesionAsync(
        string idSesion,
        CancellationToken cancellationToken);

    Task<ResultadoOpenCodeCliente<List<DTOOpenCodeAgenteInfo>>> ObtenerAgentesAsync(
        CancellationToken cancellationToken)
    {
        return Task.FromResult(
            ResultadoOpenCodeCliente<List<DTOOpenCodeAgenteInfo>>.Fallo(
                null,
                string.Empty,
                string.Empty,
                "El cliente OpenCode no implementa la consulta de agentes.",
                "not_supported"));
    }

    Task<ResultadoOpenCodeCliente<DTOOpenCodeProveedoresInfo>> ObtenerProveedoresAsync(
        CancellationToken cancellationToken)
    {
        return Task.FromResult(
            ResultadoOpenCodeCliente<DTOOpenCodeProveedoresInfo>.Fallo(
                null,
                string.Empty,
                string.Empty,
                "El cliente OpenCode no implementa la consulta de proveedores.",
                "not_supported"));
    }
}
