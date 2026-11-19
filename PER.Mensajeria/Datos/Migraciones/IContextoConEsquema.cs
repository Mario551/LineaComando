namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>Las migraciones se generan sin esquema y este se inyecta al aplicarlas (efbundle -- --esquema x).</summary>
public interface IContextoConEsquema
{
    string? Esquema { get; }
}
