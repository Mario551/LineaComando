namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Componentes con migraciones propias. Cada uno guarda su historial en una tabla
/// distinta y tiene su propia lista de tablas esperadas.
/// </summary>
public enum ComponenteMigracion
{
    Mensajeria,
    Infobip
}

/// <summary>
/// Contexto de migracion que conoce el componente al que pertenece y las tablas que
/// deberian existir cuando el esquema ya esta creado. Lo usa el repositorio de
/// historial para decidir si debe marcar la linea base.
/// </summary>
public interface IContextoConComponenteMigracion : IContextoConEsquema
{
    ComponenteMigracion Componente { get; }

    /// <summary>
    /// Tablas del componente (sin la tabla de historial) que deben existir en el esquema.
    /// </summary>
    IReadOnlyList<string> TablasEsperadas { get; }
}
