using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Tipos que llevan un archivo adjunto (imagen, video, audio y documento). El
/// texto describe cada adjunto para que la IA sepa que existio aunque el pie
/// este vacio, e indica si el modelo configurado no admite ese tipo de medio.
/// El pie del mensaje se conserva una sola vez al final.
/// </summary>
public sealed class EstrategiaRenderizadoMediosMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    private static readonly IReadOnlyDictionary<string, string> Extensiones =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = "jpeg",
            ["image/png"] = "png",
            ["image/gif"] = "gif",
            ["image/webp"] = "webp",
            ["audio/ogg"] = "ogg",
            ["audio/mpeg"] = "mp3",
            ["audio/aac"] = "aac",
            ["audio/amr"] = "amr",
            ["audio/opus"] = "opus",
            ["audio/wav"] = "wav",
            ["audio/mp4"] = "m4a",
            ["video/mp4"] = "mp4",
            ["video/3gpp"] = "3gp",
            ["video/quicktime"] = "mov",
            ["application/pdf"] = "pdf",
            ["text/plain"] = "txt",
            ["text/csv"] = "csv",
            ["application/msword"] = "doc",
            ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = "docx",
            ["application/vnd.ms-excel"] = "xls",
            ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = "xlsx",
            ["application/vnd.ms-powerpoint"] = "ppt",
            ["application/vnd.openxmlformats-officedocument.presentationml.presentation"] = "pptx",
            ["application/octet-stream"] = "bin"
        };

    private readonly ICapacidadesModeloIA capacidades;

    public EstrategiaRenderizadoMediosMensajeContexto(ICapacidadesModeloIA capacidades)
    {
        ArgumentNullException.ThrowIfNull(capacidades);
        this.capacidades = capacidades;
    }

    public IReadOnlyCollection<string> TiposMensaje { get; } =
    [
        TipoMensajeConstante.Imagen,
        TipoMensajeConstante.Video,
        TipoMensajeConstante.Audio,
        TipoMensajeConstante.Documento
    ];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        if (mensaje.Archivos.Count == 0)
        {
            return mensaje.Contenido;
        }

        IEnumerable<string> fragmentos = mensaje.Archivos
            .Select(archivo => RenderizarArchivo(mensaje.TipoMensaje, archivo));
        string texto = string.Join(" ", fragmentos);

        return string.IsNullOrWhiteSpace(mensaje.Contenido)
            ? texto
            : $"{texto} Pie: «{mensaje.Contenido}»";
    }

    private string RenderizarArchivo(string tipoMensaje, ArchivoMensajeContexto archivo)
    {
        string etiqueta = Etiqueta(tipoMensaje);
        if (!EstaDisponible(archivo))
        {
            return $"[{etiqueta} no disponible]";
        }

        string extension = ObtenerExtension(archivo.TipoContenido);
        string detalle = tipoMensaje == TipoMensajeConstante.Documento
            ? DescribirDocumento(etiqueta, archivo.NombreArchivo, extension)
            : DescribirMedio(etiqueta, extension);

        if (archivo.IDArchivoMensaje.HasValue)
        {
            detalle += $" · archivo {archivo.IDArchivoMensaje.Value}";
        }

        string fragmento = $"[{detalle}]";
        return NoAdmitido(archivo.TipoContenido)
            ? fragmento + " (no disponible para la IA)"
            : fragmento;
    }

    private static string DescribirDocumento(
        string etiqueta,
        string? nombreArchivo,
        string extension)
    {
        string detalle = etiqueta;
        if (!string.IsNullOrWhiteSpace(nombreArchivo))
        {
            detalle += $" «{nombreArchivo}»";
        }

        return string.IsNullOrEmpty(extension)
            ? detalle
            : $"{detalle} ({extension})";
    }

    private static string DescribirMedio(string etiqueta, string extension)
    {
        return string.IsNullOrEmpty(extension)
            ? etiqueta
            : $"{etiqueta} {extension}";
    }

    private bool NoAdmitido(string tipoContenido)
    {
        ClaseContenidoArchivoIA? clase = SeleccionAdjuntosEntradaIA.ObtenerClaseContenido(tipoContenido);
        return clase.HasValue
            && !SeleccionAdjuntosEntradaIA.Admite(capacidades, clase.Value);
    }

    private static bool EstaDisponible(ArchivoMensajeContexto archivo)
    {
        return !string.Equals(
                archivo.EstadoPreparacion,
                EstadoPreparacionArchivoConstante.Fallido,
                StringComparison.Ordinal)
            && archivo.Contenido is { Length: > 0 };
    }

    private static string ObtenerExtension(string tipoContenido)
    {
        if (string.IsNullOrWhiteSpace(tipoContenido))
        {
            return string.Empty;
        }

        if (Extensiones.TryGetValue(tipoContenido, out string? extension))
        {
            return extension;
        }

        int separador = tipoContenido.IndexOf('/');
        return separador >= 0 && separador < tipoContenido.Length - 1
            ? tipoContenido[(separador + 1)..].ToLowerInvariant()
            : string.Empty;
    }

    private static string Etiqueta(string tipoMensaje)
    {
        return tipoMensaje switch
        {
            TipoMensajeConstante.Imagen => "imagen",
            TipoMensajeConstante.Video => "vídeo",
            TipoMensajeConstante.Audio => "audio",
            TipoMensajeConstante.Documento => "documento",
            _ => tipoMensaje
        };
    }
}
