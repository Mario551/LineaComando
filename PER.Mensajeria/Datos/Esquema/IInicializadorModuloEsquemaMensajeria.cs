namespace PER.Mensajeria.Datos.Esquema;

/// <summary>
/// Modulo con migraciones propias (por ejemplo Infobip). El arranque no crea sus
/// tablas: solo consulta que migraciones le faltan.
/// </summary>
public interface IInicializadorModuloEsquemaMensajeria
{
    /// <summary>
    /// Nombre del modulo tal y como aparece en <c>--modulos-mensajeria</c>.
    /// </summary>
    string Nombre { get; }

    Task<IReadOnlyList<string>> ObtenerPendientesAsync(
        ConfiguracionInicializacionEsquemaMensajeria configuracion,
        CancellationToken cancellationToken);
}
