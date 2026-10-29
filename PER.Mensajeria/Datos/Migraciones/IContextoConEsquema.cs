namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Contexto cuyo modelo relacional depende del esquema destino. Las migraciones se
/// generan sin esquema y este se inyecta en tiempo de ejecucion (efbundle -- --esquema x).
/// </summary>
public interface IContextoConEsquema
{
    string? Esquema { get; }
}
