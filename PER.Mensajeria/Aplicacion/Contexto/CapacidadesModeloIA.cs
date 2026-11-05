namespace PER.Mensajeria.Aplicacion.Contexto;

/// <summary>
/// Capacidades de entrada admitidas por el modelo de IA configurado. El texto
/// siempre esta soportado; el resto se consulta antes de adjuntar medios.
/// </summary>
public class CapacidadesModeloIA : ICapacidadesModeloIA
{
    public bool Imagen { get; set; }
    public bool Audio { get; set; }
    public bool Video { get; set; }
    public bool Documento { get; set; }
}
