using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;

/// <summary>Un tipo desactivado se registra como no_soportado y se notifica al administrador.</summary>
public sealed class ConfiguracionTiposMensajeEntrada
{
    private HashSet<string> desactivados = new(StringComparer.Ordinal);

    public HashSet<string> Desactivados
    {
        get => desactivados;
        set => desactivados = value is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : new HashSet<string>(value, StringComparer.Ordinal);
    }

    /// <summary>Por defecto las reacciones solo se registran.</summary>
    public bool OrquestarReacciones { get; set; }

    public bool EstaDesactivado(string? tipoMensaje)
    {
        return tipoMensaje is not null && desactivados.Contains(tipoMensaje);
    }

    public void Validar()
    {
        foreach (string tipo in desactivados)
        {
            if (string.IsNullOrWhiteSpace(tipo))
            {
                throw new ArgumentException(
                    "La lista de tipos de mensaje desactivados no admite valores vacios.",
                    nameof(Desactivados));
            }

            if (!TipoMensajeConstante.Todos.Contains(tipo))
            {
                throw new ArgumentException(
                    $"El tipo de mensaje '{tipo}' no existe en el catalogo de tipos genericos.",
                    nameof(Desactivados));
            }

            if (string.Equals(tipo, TipoMensajeConstante.Texto, StringComparison.Ordinal)
                || string.Equals(tipo, TipoMensajeConstante.NoSoportado, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"El tipo de mensaje '{tipo}' no se puede desactivar.",
                    nameof(Desactivados));
            }
        }
    }
}
