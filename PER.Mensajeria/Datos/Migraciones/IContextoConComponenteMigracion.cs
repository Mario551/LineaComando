namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>Cada componente tiene su tabla de historial y su lista de tablas esperadas.</summary>
public enum ComponenteMigracion
{
    Mensajeria,
    Infobip
}

public interface IContextoConComponenteMigracion : IContextoConEsquema
{
    ComponenteMigracion Componente { get; }

    /// <summary>Sin la tabla de historial.</summary>
    IReadOnlyList<string> TablasEsperadas { get; }
}
