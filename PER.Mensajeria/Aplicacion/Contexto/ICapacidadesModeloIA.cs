namespace PER.Mensajeria.Aplicacion.Contexto;

/// <summary>
/// Capacidades de entrada del modelo de IA configurado, registradas por el
/// builder de la intencion de contexto.
/// </summary>
public interface ICapacidadesModeloIA
{
    bool Imagen { get; }
    bool Audio { get; }
    bool Video { get; }
    bool Documento { get; }
}
