using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

/// <summary>
/// Lector compartido de la respuesta terminal de la IA. Despacha cada elemento
/// de <c>mensajes[]</c> a la estrategia de su tipo y conserva el orden.
/// </summary>
public sealed class LectorMensajesSalientes : ILectorMensajesSalientes
{
    private readonly IReadOnlyDictionary<string, IEstrategiaLecturaMensajeSaliente> estrategias;
    private readonly IReadOnlyList<string> tiposDisponibles;
    private readonly IReadOnlyList<string> descripcionesProtocolo;

    public LectorMensajesSalientes(
        IEnumerable<IEstrategiaLecturaMensajeSaliente> estrategias,
        ConfiguracionTiposMensajeSalida? configuracion = null)
    {
        ArgumentNullException.ThrowIfNull(estrategias);

        Dictionary<string, IEstrategiaLecturaMensajeSaliente> indice =
            new(StringComparer.Ordinal);
        List<IEstrategiaLecturaMensajeSaliente> registradas = [];

        foreach (IEstrategiaLecturaMensajeSaliente estrategia in estrategias)
        {
            ArgumentNullException.ThrowIfNull(estrategia);

            if (indice.TryGetValue(
                estrategia.TipoMensaje,
                out IEstrategiaLecturaMensajeSaliente? existente))
            {
                throw new InvalidOperationException(
                    $"El tipo de mensaje '{estrategia.TipoMensaje}' lo declaran las estrategias "
                    + $"'{existente.GetType().Name}' y '{estrategia.GetType().Name}'.");
            }

            indice[estrategia.TipoMensaje] = estrategia;
            registradas.Add(estrategia);
        }

        ConfiguracionTiposMensajeSalida configuracionFinal =
            configuracion ?? new ConfiguracionTiposMensajeSalida();
        configuracionFinal.Validar(indice.Keys.ToList());

        this.estrategias = indice;

        List<IEstrategiaLecturaMensajeSaliente> disponibles = [];
        foreach (IEstrategiaLecturaMensajeSaliente estrategia in registradas)
        {
            if (configuracionFinal.EstaDesactivado(estrategia.TipoMensaje))
            {
                continue;
            }

            disponibles.Add(estrategia);
        }

        tiposDisponibles = disponibles
            .Select(estrategia => estrategia.TipoMensaje)
            .ToList();
        descripcionesProtocolo = disponibles
            .Select(estrategia => estrategia.DescripcionProtocolo)
            .ToList();
    }

    public IReadOnlyCollection<string> TiposDisponibles => tiposDisponibles;

    public IReadOnlyCollection<string> DescripcionesProtocolo =>
        descripcionesProtocolo;

    public ResultadoLecturaMensajesSalientes Leer(JsonElement raiz)
    {
        List<MensajeSalienteContexto> mensajes = [];
        List<string> errores = [];

        if (raiz.ValueKind == JsonValueKind.Object
            && raiz.TryGetProperty("mensajes", out JsonElement mensajesJson)
            && mensajesJson.ValueKind == JsonValueKind.Array)
        {
            LeerElementos(mensajesJson, mensajes, errores);
            return new ResultadoLecturaMensajesSalientes(mensajes, errores);
        }

        string? contenido = JsonMensajeSaliente.LeerTexto(raiz, "contenido");
        if (!string.IsNullOrWhiteSpace(contenido))
        {
            mensajes.Add(new MensajeSalienteContexto
            {
                TipoMensaje = TipoMensajeConstante.Texto,
                Contenido = contenido,
                FechaMensaje = DateTime.Now
            });
        }

        return new ResultadoLecturaMensajesSalientes(mensajes, errores);
    }

    private void LeerElementos(
        JsonElement mensajesJson,
        List<MensajeSalienteContexto> mensajes,
        List<string> errores)
    {
        int indice = 0;
        foreach (JsonElement elemento in mensajesJson.EnumerateArray())
        {
            string tipo = JsonMensajeSaliente.LeerTexto(elemento, "tipoMensaje")
                ?? TipoMensajeConstante.Texto;

            if (!estrategias.TryGetValue(
                tipo,
                out IEstrategiaLecturaMensajeSaliente? estrategia)
                || !tiposDisponibles.Contains(tipo, StringComparer.Ordinal))
            {
                errores.Add(
                    $"mensajes[{indice}]: El tipo de mensaje '{tipo}' no está disponible. "
                    + $"Tipos disponibles: {string.Join(", ", tiposDisponibles)}.");
                indice++;
                continue;
            }

            ResultadoLecturaMensajeSaliente resultado = estrategia.Leer(elemento);
            if (resultado.Exitoso && resultado.Mensaje is not null)
            {
                mensajes.Add(resultado.Mensaje);
            }
            else
            {
                errores.AddRange(
                    resultado.Errores.Select(error => $"mensajes[{indice}]: {error}"));
            }

            indice++;
        }
    }
}
