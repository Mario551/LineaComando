namespace PER.Mensajeria.Aplicacion.Contexto.VerArchivoContexto;

/// <summary>
/// Resultado de intentar recuperar un adjunto por su numero de archivo. Cuando
/// <see cref="Disponible"/> es <c>false</c>, <see cref="Contenido"/> describe el
/// motivo para que la IA lo conozca y pueda continuar el turno.
/// </summary>
public sealed class ResultadoVerArchivoContexto
{
    public long IDArchivoMensaje { get; init; }

    public bool Disponible { get; init; }

    public string Contenido { get; init; } = string.Empty;

    /// <summary>
    /// Archivo con su contenido cargado. Solo se rellena cuando esta disponible
    /// y se usa para adjuntar el medio en las iteraciones restantes del turno.
    /// </summary>
    public ArchivoMensajeContexto? Archivo { get; init; }
}
