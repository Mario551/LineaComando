namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;

/// <summary>
/// Configuracion comun de cualquier modelo servido por OpenRouter. Las
/// configuraciones concretas fijan el modelo, el proveedor y las capacidades
/// por defecto; el host puede sobrescribirlas al registrar el modelo.
/// </summary>
public abstract class ConfiguracionModeloOpenRouter
{
    protected ConfiguracionModeloOpenRouter(
        string promptAgente,
        string modelo,
        string proveedor,
        int limiteVentanaTokens)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(promptAgente);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelo);
        ArgumentException.ThrowIfNullOrWhiteSpace(proveedor);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limiteVentanaTokens);

        PromptAgente = promptAgente;
        Modelo = modelo;
        Proveedor = proveedor;
        LimiteVentanaTokens = limiteVentanaTokens;
    }

    public string PromptAgente { get; }
    public string Modelo { get; set; }
    public string Proveedor { get; set; }
    public int LimiteVentanaTokens { get; set; }
    public int MaximoTokens { get; set; } = 30000;
    public decimal? Temperatura { get; set; }
    public bool? RazonamientoHabilitado { get; set; }
    public string? EsfuerzoRazonamiento { get; set; }
    public int? MaximoTokensRazonamiento { get; set; }
    public bool? ExcluirRazonamiento { get; set; }
    public int MaximoLlamadasCompactacion { get; set; } = 32;

    /// <summary>
    /// Tamano maximo del contenido de un archivo para adjuntarlo a la IA. Los
    /// archivos mayores se omiten y se registran en el log.
    /// </summary>
    public long TamanoMaximoBytesIA { get; set; } = SeleccionAdjuntosEntradaIA.TamanoMaximoBytesPorDefecto;

    /// <summary>
    /// Tipos de contenido que el modelo acepta como entrada. El texto siempre
    /// esta soportado; el host puede ajustar estos valores al configurar el
    /// modelo.
    /// </summary>
    public CapacidadesModeloIA Capacidades { get; } = new();

    /// <summary>
    /// Indica si la solicitud con tools debe fijar parallel_tool_calls=false.
    /// Se desactiva para los modelos cuyo proveedor no admite el parametro.
    /// </summary>
    public bool EnviarLlamadasHerramientasParalelas { get; set; } = true;

    /// <summary>
    /// Indica si la solicitud con tools debe fijar response_format=json_object.
    /// Algunos modelos dejan de emitir tool_calls nativas cuando se fuerza el
    /// formato JSON, por lo que se desactiva solo en ese caso.
    /// </summary>
    public bool EnviarFormatoRespuestaJsonConHerramientas { get; set; } = true;
}
