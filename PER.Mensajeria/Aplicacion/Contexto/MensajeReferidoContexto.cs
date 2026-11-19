namespace PER.Mensajeria.Aplicacion.Contexto;

public sealed class MensajeReferidoContexto
{
    public long IDMensaje { get; set; }
    public string TipoMensaje { get; set; } = string.Empty;
    public string? Contenido { get; set; }
    public string Direccion { get; set; } = string.Empty;
}
