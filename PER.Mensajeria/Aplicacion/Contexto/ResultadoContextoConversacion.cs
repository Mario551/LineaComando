namespace PER.Mensajeria.Aplicacion.Contexto;

public class ResultadoContextoConversacion
{
    public ResultadoContextoConversacionTipo TipoResultado { get; set; }
    public string? Error { get; set; }
    public List<MensajeSalienteContexto> MensajesSalientes { get; set; } = [];
    public ResultadoCompactacionIntencionContexto? Compactacion { get; set; }
    public int? IteracionesRealizadas { get; set; }
    public int? MaximoIteraciones { get; set; }
    public string? UltimaAccionDecidida { get; set; }
}
