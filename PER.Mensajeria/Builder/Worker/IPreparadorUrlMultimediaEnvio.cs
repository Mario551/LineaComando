using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Builder.Worker;

/// <summary>
/// Resuelve, justo antes de enviar, las referencias de los archivos multimedia de
/// un mensaje saliente. La URL se sustituye solo en la copia en memoria del envio;
/// nunca se persiste en <c>per_archivos_mensaje</c>.
/// </summary>
public interface IPreparadorUrlMultimediaEnvio
{
    /// <summary>
    /// Prepara las URL del mensaje. Cada llamada consulta de nuevo a los proveedores
    /// para que un reintento use una URL nueva.
    /// </summary>
    Task<ResultadoPreparacionUrlMultimedia> PrepararAsync(
        DTOEnvioMensajePendiente mensaje,
        CancellationToken cancellationToken);
}

/// <summary>Resultado de preparar las URL de un mensaje saliente.</summary>
public sealed class ResultadoPreparacionUrlMultimedia
{
    private ResultadoPreparacionUrlMultimedia(bool correcta, string? error)
    {
        Correcta = correcta;
        Error = error;
    }

    /// <summary>Indica si todas las URL que habia que preparar son validas.</summary>
    public bool Correcta { get; }

    /// <summary>Motivo del fallo, si la preparacion no fue correcta.</summary>
    public string? Error { get; }

    /// <summary>La preparacion termino correctamente.</summary>
    public static ResultadoPreparacionUrlMultimedia Valida()
    {
        return new ResultadoPreparacionUrlMultimedia(true, null);
    }

    /// <summary>La preparacion fallo por el motivo indicado.</summary>
    public static ResultadoPreparacionUrlMultimedia Fallida(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new ResultadoPreparacionUrlMultimedia(false, error);
    }
}
