using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;
using PER.Mensajeria.Core.Multimedia;

namespace PER.Mensajeria.Aplicacion.Contexto.Multimedia;

/// <summary>
/// Valida que los identificadores multimedia que elige la IA existan en los
/// resultados de comando de la linea actual, sigan vigentes y no superen el
/// maximo por respuesta. Los mensajes validos se transforman en mensajes
/// salientes con la referencia del elemento, nunca con una URL.
/// </summary>
public sealed class ValidadorSalidasContexto : IValidadorSalidasContexto
{
    /// <summary>Tipo de la entrada que guarda el resultado de un comando.</summary>
    public const string TipoEntradaResultadoComando = "resultado_comando";

    /// <summary>Longitud maxima del pie de un mensaje multimedia.</summary>
    public const int LongitudMaximaPie = 1024;

    private const string TipoMensajeMultimedia =
        EstrategiaLecturaMultimediaMensajeSaliente.TipoMensajeMultimedia;

    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ConfiguracionMultimediaComando configuracion;
    private readonly IRegistroProveedoresUrlMultimedia registroProveedores;
    private readonly TimeProvider timeProvider;

    public ValidadorSalidasContexto(
        ConfiguracionMultimediaComando? configuracion = null,
        IRegistroProveedoresUrlMultimedia? registroProveedores = null,
        TimeProvider? timeProvider = null)
    {
        this.configuracion = configuracion ?? new ConfiguracionMultimediaComando();
        this.registroProveedores = registroProveedores ?? new RegistroProveedoresUrlMultimedia();
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public ResultadoValidacionSalidasContexto Validar(
        IReadOnlyList<MensajeSalienteContexto> mensajes,
        IReadOnlyList<MetadataEntradaContextoIA> entradasContexto)
    {
        ArgumentNullException.ThrowIfNull(mensajes);
        ArgumentNullException.ThrowIfNull(entradasContexto);

        Dictionary<string, ElementoEncontrado> elementos = IndexarElementos(entradasContexto);
        List<string> errores = [];
        List<MensajeSalienteContexto> transformados = [];
        int medios = 0;

        for (int indice = 0; indice < mensajes.Count; indice++)
        {
            MensajeSalienteContexto mensaje = mensajes[indice];
            if (mensaje.TipoMensaje != TipoMensajeMultimedia)
            {
                transformados.Add(mensaje);
                continue;
            }

            medios++;
            if (medios > configuracion.MaximoMediosPorRespuesta)
            {
                errores.Add(
                    $"mensajes[{indice}]: se superó el máximo de "
                    + $"{configuracion.MaximoMediosPorRespuesta} medios por respuesta");
                continue;
            }

            string? identificador = mensaje.IdentificadorMultimedia;
            if (string.IsNullOrWhiteSpace(identificador)
                || !elementos.TryGetValue(identificador, out ElementoEncontrado? encontrado))
            {
                errores.Add(
                    $"mensajes[{indice}]: el multimedia '{identificador}' "
                    + "no existe en esta conversación");
                continue;
            }

            if (YaNoVigente(encontrado.VigenteHasta))
            {
                errores.Add(
                    $"mensajes[{indice}]: el multimedia '{identificador}' ya no está vigente");
                continue;
            }

            transformados.Add(Transformar(mensaje, encontrado));
        }

        if (errores.Count > 0)
        {
            return ResultadoValidacionSalidasContexto.Invalido(mensajes, errores);
        }

        return ResultadoValidacionSalidasContexto.Valido(transformados);
    }

    /// <summary>
    /// Arma el pie con el texto del host y despues el comentario de la IA, separados
    /// por un salto de linea. Si supera <see cref="LongitudMaximaPie"/>, se recorta
    /// solo el comentario de la IA.
    /// </summary>
    public static string? ArmarPie(string? pieHost, string? comentario)
    {
        bool hayHost = !string.IsNullOrWhiteSpace(pieHost);
        bool hayComentario = !string.IsNullOrWhiteSpace(comentario);

        if (!hayHost)
        {
            if (!hayComentario)
            {
                return null;
            }

            return comentario!.Length <= LongitudMaximaPie
                ? comentario
                : comentario[..LongitudMaximaPie];
        }

        if (!hayComentario)
        {
            return pieHost;
        }

        int longitudComentario = LongitudMaximaPie - pieHost!.Length - 1;
        if (longitudComentario <= 0)
        {
            return pieHost;
        }

        string comentarioRecortado = comentario!.Length <= longitudComentario
            ? comentario
            : comentario[..longitudComentario];

        return pieHost + Environment.NewLine + comentarioRecortado;
    }

    private bool YaNoVigente(DateTimeOffset? vigenteHasta)
    {
        return vigenteHasta.HasValue
            && vigenteHasta.Value <= timeProvider.GetLocalNow();
    }

    private MensajeSalienteContexto Transformar(
        MensajeSalienteContexto mensaje,
        ElementoEncontrado encontrado)
    {
        ElementoMultimedia elemento = encontrado.Elemento;
        string proveedor = string.IsNullOrWhiteSpace(elemento.Referencia.Proveedor)
            ? registroProveedores.Predeterminado ?? string.Empty
            : elemento.Referencia.Proveedor;

        return new MensajeSalienteContexto
        {
            TipoMensaje = elemento.TipoContenido.TipoMensaje,
            TelefonoOrigen = mensaje.TelefonoOrigen,
            TelefonoDestino = mensaje.TelefonoDestino,
            Contenido = ArmarPie(elemento.Pie, mensaje.ComentarioMultimedia),
            FechaMensaje = mensaje.FechaMensaje,
            Archivos =
            [
                new ArchivoMensajeContexto
                {
                    NombreArchivo = elemento.NombreArchivo,
                    TipoContenido = elemento.TipoContenido.Mime,
                    TamanoBytes = elemento.TamanoBytes,
                    UbicacionArchivo = elemento.Referencia.Clave,
                    ProveedorAlmacenamiento = proveedor,
                    IdentificadorExternoArchivo =
                        $"{encontrado.IDEntrada}:{elemento.Identificador}"
                }
            ]
        };
    }

    /// <summary>
    /// Indexa los elementos de los resultados de forma 1 de la linea actual. Con
    /// identificadores repetidos gana el resultado mas reciente.
    /// </summary>
    private static Dictionary<string, ElementoEncontrado> IndexarElementos(
        IReadOnlyList<MetadataEntradaContextoIA> entradasContexto)
    {
        Dictionary<string, ElementoEncontrado> indice = new(StringComparer.Ordinal);

        foreach (MetadataEntradaContextoIA entrada in entradasContexto
                     .Where(entrada => entrada.IDTipoEntradaContextoIA == TipoEntradaResultadoComando)
                     .OrderBy(entrada => entrada.Orden)
                     .ThenBy(entrada => entrada.ID))
        {
            if (!TryLeerResultado(entrada.Contenido, out ResultadoMultimediaComando? resultado))
            {
                continue;
            }

            foreach (ElementoMultimedia elemento in resultado.Elementos)
            {
                indice[elemento.Identificador] = new ElementoEncontrado(
                    elemento,
                    resultado.VigenteHasta,
                    entrada.ID);
            }
        }

        return indice;
    }

    private static bool TryLeerResultado(
        string? contenido,
        out ResultadoMultimediaComando resultado)
    {
        resultado = null!;
        if (string.IsNullOrWhiteSpace(contenido))
        {
            return false;
        }

        try
        {
            using JsonDocument documento = JsonDocument.Parse(contenido);
            JsonElement raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object
                || !TieneArregloElementos(raiz))
            {
                return false;
            }

            ResultadoMultimediaComando? leido =
                raiz.Deserialize<ResultadoMultimediaComando>(Opciones);
            if (leido is null)
            {
                return false;
            }

            leido.Validar();
            resultado = leido;
            return true;
        }
        catch (Exception excepcion) when (excepcion is JsonException or ArgumentException)
        {
            return false;
        }
    }

    private static bool TieneArregloElementos(JsonElement raiz)
    {
        foreach (JsonProperty propiedad in raiz.EnumerateObject())
        {
            if (string.Equals(propiedad.Name, "elementos", StringComparison.OrdinalIgnoreCase)
                && propiedad.Value.ValueKind == JsonValueKind.Array)
            {
                return true;
            }
        }

        return false;
    }

    private sealed record ElementoEncontrado(
        ElementoMultimedia Elemento,
        DateTimeOffset? VigenteHasta,
        long IDEntrada);
}
