namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;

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
    public int? LimiteTokensCompactacion { get; set; }
    public int MaximoTokens { get; set; } = 30000;
    public decimal? Temperatura { get; set; }
    public bool? RazonamientoHabilitado { get; set; }
    public string? EsfuerzoRazonamiento { get; set; }
    public int? MaximoTokensRazonamiento { get; set; }
    public bool? ExcluirRazonamiento { get; set; }
    public int MaximoLlamadasCompactacion { get; set; } = 32;

    public long TamanoMaximoBytesIA { get; set; } = SeleccionAdjuntosEntradaIA.TamanoMaximoBytesPorDefecto;

    public CapacidadesModeloIA Capacidades { get; } = new();

    /// <summary>Se desactiva si el proveedor no admite parallel_tool_calls.</summary>
    public bool EnviarLlamadasHerramientasParalelas { get; set; } = true;

    /// <summary>Se desactiva en modelos que con json_object dejan de emitir tool_calls nativas.</summary>
    public bool EnviarFormatoRespuestaJsonConHerramientas { get; set; } = true;

    public void ValidarLimitesVentana()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(LimiteVentanaTokens, nameof(LimiteVentanaTokens));

        if (LimiteTokensCompactacion.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
                LimiteTokensCompactacion.Value,
                nameof(LimiteTokensCompactacion));
            if (LimiteTokensCompactacion.Value > LimiteVentanaTokens)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(LimiteTokensCompactacion),
                    LimiteTokensCompactacion.Value,
                    "El limite de tokens de compactacion no puede superar el limite de la ventana.");
            }
        }
    }

    public int ObtenerUmbralCompactacionTokens()
    {
        ValidarLimitesVentana();
        return LimiteTokensCompactacion
            ?? CalculadorUmbralVentanaContexto.CalcularUmbralPorDefecto(LimiteVentanaTokens);
    }
}
