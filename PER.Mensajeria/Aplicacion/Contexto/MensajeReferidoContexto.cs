namespace PER.Mensajeria.Aplicacion.Contexto;

/// <summary>
/// Datos minimos del mensaje citado por un mensaje entrante.
/// </summary>
public sealed class MensajeReferidoContexto
{
    public long IDMensaje { get; set; }
    public string TipoMensaje { get; set; } = string.Empty;
    public string? Contenido { get; set; }
    public string Direccion { get; set; } = string.Empty;
}
