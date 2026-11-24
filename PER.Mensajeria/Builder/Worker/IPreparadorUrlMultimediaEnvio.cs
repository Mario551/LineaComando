using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Builder.Worker;

/// <summary>Devuelve una copia con las URLs; el mensaje recibido conserva sus claves y nada se persiste.</summary>
public interface IPreparadorUrlMultimediaEnvio
{
    /// <summary>Consulta siempre a los proveedores para que un reintento use una URL nueva.</summary>
    Task<ResultadoPreparacionUrlMultimedia> PrepararAsync(
        DTOEnvioMensajePendiente mensaje,
        CancellationToken cancellationToken);
}

public sealed class ResultadoPreparacionUrlMultimedia
{
    private ResultadoPreparacionUrlMultimedia(
        bool correcta,
        string? error,
        DTOEnvioMensajePendiente? mensaje)
    {
        Correcta = correcta;
        Error = error;
        Mensaje = mensaje;
    }

    public bool Correcta { get; }

    public string? Error { get; }

    /// <summary>Solo si es correcta: la copia lista para el adaptador del canal.</summary>
    public DTOEnvioMensajePendiente? Mensaje { get; }

    public static ResultadoPreparacionUrlMultimedia Valida(DTOEnvioMensajePendiente mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        return new ResultadoPreparacionUrlMultimedia(true, null, mensaje);
    }

    public static ResultadoPreparacionUrlMultimedia Fallida(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new ResultadoPreparacionUrlMultimedia(false, error, null);
    }
}
