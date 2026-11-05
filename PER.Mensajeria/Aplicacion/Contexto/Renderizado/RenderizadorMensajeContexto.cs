using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado;

/// <summary>
/// Elige la estrategia de renderizado por tipo de mensaje. Si no hay estrategia
/// para el tipo devuelve el contenido tal cual. Cuando el mensaje cita a otro y
/// el citado se resolvio, antepone <c>En respuesta a: «...» — ...</c>.
/// </summary>
public sealed class RenderizadorMensajeContexto : IRenderizadorMensajeContexto
{
    private const int LongitudMaximaCita = 200;
    private const string SufijoRecorte = "…";

    private readonly IReadOnlyDictionary<string, IEstrategiaRenderizadoMensajeContexto> estrategias;

    public RenderizadorMensajeContexto(
        IEnumerable<IEstrategiaRenderizadoMensajeContexto> estrategias)
    {
        ArgumentNullException.ThrowIfNull(estrategias);

        Dictionary<string, IEstrategiaRenderizadoMensajeContexto> indice =
            new(StringComparer.Ordinal);

        foreach (IEstrategiaRenderizadoMensajeContexto estrategia in estrategias)
        {
            foreach (string tipo in estrategia.TiposMensaje)
            {
                if (indice.TryGetValue(tipo, out IEstrategiaRenderizadoMensajeContexto? existente))
                {
                    throw new InvalidOperationException(
                        $"El tipo de mensaje '{tipo}' lo declaran las estrategias "
                        + $"'{existente.GetType().Name}' y '{estrategia.GetType().Name}'.");
                }

                indice[tipo] = estrategia;
            }
        }

        this.estrategias = indice;
    }

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        IEstrategiaRenderizadoMensajeContexto? estrategia =
            estrategias.GetValueOrDefault(mensaje.TipoMensaje);
        string? texto = estrategia is null
            ? mensaje.Contenido
            : estrategia.Renderizar(mensaje);

        if (estrategia?.IncluyeCitaPropia == true || mensaje.MensajeReferido is null)
        {
            return texto;
        }

        if (texto is null)
        {
            return null;
        }

        string cita = Recortar(mensaje.MensajeReferido.Contenido);
        return $"En respuesta a: «{cita}» — {texto}";
    }

    private static string Recortar(string? contenido)
    {
        string texto = contenido ?? string.Empty;
        return texto.Length <= LongitudMaximaCita
            ? texto
            : texto[..LongitudMaximaCita] + SufijoRecorte;
    }
}
