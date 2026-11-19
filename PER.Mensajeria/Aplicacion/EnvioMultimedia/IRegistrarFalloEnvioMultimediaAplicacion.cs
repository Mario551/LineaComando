using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.EnvioMultimedia;

/// <summary>El primer fallo deja el envío pendiente; el segundo lo marca fallido y avisa al administrador.</summary>
public interface IRegistrarFalloEnvioMultimediaAplicacion
{
    Task<ResultadoRegistroFalloEnvioMultimedia> EjecutarAsync(
        DTOEnvioMensajePendiente mensaje,
        string error,
        CancellationToken cancellationToken);
}

public sealed class ResultadoRegistroFalloEnvioMultimedia
{
    /// <summary>Sigue pendiente y debe volver al final de la cola.</summary>
    public bool Reintentar { get; init; }

    /// <summary>Ya no estaba pendiente; no se modificó.</summary>
    public bool YaResuelto { get; init; }

    /// <summary>Incluye el fallo actual.</summary>
    public int Intentos { get; init; }
}
