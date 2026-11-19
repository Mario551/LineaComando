using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Builder.Worker;

/// <summary>La URL solo se sustituye en la copia en memoria; nunca se persiste.</summary>
public interface IPreparadorUrlMultimediaEnvio
{
    /// <summary>Consulta siempre a los proveedores para que un reintento use una URL nueva.</summary>
    Task<ResultadoPreparacionUrlMultimedia> PrepararAsync(
        DTOEnvioMensajePendiente mensaje,
        CancellationToken cancellationToken);
}

public sealed class ResultadoPreparacionUrlMultimedia
{
    private ResultadoPreparacionUrlMultimedia(bool correcta, string? error)
    {
        Correcta = correcta;
        Error = error;
    }

    public bool Correcta { get; }

    public string? Error { get; }

    public static ResultadoPreparacionUrlMultimedia Valida()
    {
        return new ResultadoPreparacionUrlMultimedia(true, null);
    }

    public static ResultadoPreparacionUrlMultimedia Fallida(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new ResultadoPreparacionUrlMultimedia(false, error);
    }
}
