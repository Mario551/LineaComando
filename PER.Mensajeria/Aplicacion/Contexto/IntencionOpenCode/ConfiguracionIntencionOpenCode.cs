using PER.Mensajeria.Aplicacion.Contexto;

namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;

public sealed class ConfiguracionIntencionOpenCode
{
    public ConfiguracionIntencionOpenCode(
        string promptAgente,
        string nombreAgente)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(promptAgente);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreAgente);

        PromptAgente = promptAgente;
        NombreAgente = nombreAgente;
    }

    public string PromptAgente { get; }
    public string NombreAgente { get; }
    public Uri? Servidor { get; set; }
    public ConfiguracionAutenticacionBasicaOpenCode? AutenticacionBasica { get; set; }
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Capacidades de entrada del agente de OpenCode. Por defecto solo texto;
    /// el host puede ampliarlas al configurar la intencion.
    /// </summary>
    public CapacidadesModeloIA Capacidades { get; } = new();

    /// <summary>
    /// Tamano maximo del contenido de un archivo para adjuntarlo a la IA. Los
    /// archivos mayores se omiten y se registran en el log.
    /// </summary>
    public long TamanoMaximoBytesIA { get; set; } = SeleccionAdjuntosEntradaIA.TamanoMaximoBytesPorDefecto;
}
