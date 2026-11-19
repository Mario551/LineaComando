namespace PER.Mensajeria.Aplicacion.Contexto.VerArchivoContexto;

/// <summary>Si no está disponible, Contenido explica el motivo a la IA.</summary>
public sealed class ResultadoVerArchivoContexto
{
    public long IDArchivoMensaje { get; init; }

    public bool Disponible { get; init; }

    public string Contenido { get; init; } = string.Empty;

    public ArchivoMensajeContexto? Archivo { get; init; }
}
