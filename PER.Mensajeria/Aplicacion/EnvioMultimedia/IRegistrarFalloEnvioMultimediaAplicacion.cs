using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.EnvioMultimedia;

/// <summary>
/// Registra en la base de datos el fallo de un envio con multimedia. El primer fallo
/// deja el envio pendiente y cuenta el intento; el segundo lo marca fallido y avisa
/// al administrador.
/// </summary>
public interface IRegistrarFalloEnvioMultimediaAplicacion
{
    Task<ResultadoRegistroFalloEnvioMultimedia> EjecutarAsync(
        DTOEnvioMensajePendiente mensaje,
        string error,
        CancellationToken cancellationToken);
}

/// <summary>Resultado de registrar un fallo de envio con multimedia.</summary>
public sealed class ResultadoRegistroFalloEnvioMultimedia
{
    /// <summary>El envio sigue pendiente y debe volver al final de la cola.</summary>
    public bool Reintentar { get; init; }

    /// <summary>El envio ya no estaba pendiente, por lo que no se modifico.</summary>
    public bool YaResuelto { get; init; }

    /// <summary>Numero de intentos registrados, incluido el fallo actual.</summary>
    public int Intentos { get; init; }
}
