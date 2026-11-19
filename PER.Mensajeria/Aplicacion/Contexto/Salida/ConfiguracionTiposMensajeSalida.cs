using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

/// <summary>Un tipo desactivado deja de estar disponible para la IA.</summary>
public sealed class ConfiguracionTiposMensajeSalida
{
    private HashSet<string> desactivados = new(StringComparer.Ordinal);

    public HashSet<string> Desactivados
    {
        get => desactivados;
        set => desactivados = value is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : new HashSet<string>(value, StringComparer.Ordinal);
    }

    public bool EstaDesactivado(string? tipoMensaje)
    {
        return tipoMensaje is not null && desactivados.Contains(tipoMensaje);
    }

    /// <summary><c>texto</c> no se puede desactivar ni se admiten valores vacios.</summary>
    public void ValidarValores()
    {
        foreach (string tipo in desactivados)
        {
            if (string.IsNullOrWhiteSpace(tipo))
            {
                throw new ArgumentException(
                    "La lista de tipos de mensaje de salida desactivados no admite valores vacios.",
                    nameof(Desactivados));
            }

            if (string.Equals(tipo, TipoMensajeConstante.Texto, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"El tipo de mensaje '{tipo}' no se puede desactivar.",
                    nameof(Desactivados));
            }
        }
    }

    /// <summary>Ademas exige que cada tipo desactivado tenga estrategia de lectura.</summary>
    public void Validar(IReadOnlyCollection<string> tiposConEstrategia)
    {
        ArgumentNullException.ThrowIfNull(tiposConEstrategia);
        ValidarValores();

        foreach (string tipo in desactivados)
        {
            if (!tiposConEstrategia.Contains(tipo, StringComparer.Ordinal))
            {
                throw new ArgumentException(
                    $"El tipo de mensaje de salida '{tipo}' no tiene una estrategia de lectura registrada.",
                    nameof(Desactivados));
            }
        }
    }
}
