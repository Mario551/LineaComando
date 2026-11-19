namespace PER.Mensajeria.Datos.Esquema;

/// <summary>El arranque no crea sus tablas: solo consulta qué migraciones le faltan.</summary>
public interface IInicializadorModuloEsquemaMensajeria
{
    /// <summary>Como aparece en --modulos-mensajeria.</summary>
    string Nombre { get; }

    Task<IReadOnlyList<string>> ObtenerPendientesAsync(
        ConfiguracionInicializacionEsquemaMensajeria configuracion,
        CancellationToken cancellationToken);
}
