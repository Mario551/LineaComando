namespace PER.Mensajeria.Aplicacion.Contexto;

using PER.Mensajeria.Core.Constante;

/// <summary>
/// Clase de contenido de un archivo a efectos de enviarlo a un modelo de IA.
/// </summary>
public enum ClaseContenidoArchivoIA
{
    Imagen,
    Audio,
    Video,
    Documento
}

/// <summary>
/// Archivo que puede adjuntarse a una llamada a la IA junto con la clase de
/// contenido que le corresponde.
/// </summary>
public sealed class AdjuntoEntradaIA
{
    public required ArchivoMensajeContexto Archivo { get; init; }

    public required ClaseContenidoArchivoIA Clase { get; init; }
}

/// <summary>
/// Decide que archivos del turno de llegada acompanan a cada entrada
/// <c>mensaje_entrada</c>: solo los que tienen contenido descargado en memoria,
/// cuyo tipo admite el modelo y que no superan el limite configurado.
/// </summary>
public static class SeleccionAdjuntosEntradaIA
{
    public const long TamanoMaximoBytesPorDefecto = 20L * 1024 * 1024;

    private const string TipoEntradaMensajeEntrada = "mensaje_entrada";

    /// <summary>
    /// Devuelve los archivos que acompanan a una entrada concreta. En turnos
    /// posteriores al de llegada del archivo no se devuelve nada.
    /// </summary>
    public static IReadOnlyList<AdjuntoEntradaIA> ObtenerDeEntrada(
        SolicitudIntencionContexto solicitud,
        MetadataEntradaContextoIA entrada,
        ICapacidadesModeloIA capacidades,
        long tamanoMaximoBytes,
        Action<AdjuntoEntradaIA>? alOmitirPorTamano = null)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(entrada);
        ArgumentNullException.ThrowIfNull(capacidades);

        if (entrada.IDRolContextoIA != "user"
            || entrada.IDTipoEntradaContextoIA != TipoEntradaMensajeEntrada
            || !EsTurnoDeLlegada(solicitud, entrada))
        {
            return [];
        }

        List<AdjuntoEntradaIA> resultado = [];
        foreach (ArchivoMensajeContexto archivo in ObtenerArchivosMensaje(
            solicitud.Solicitud,
            entrada.IDMensaje))
        {
            AdjuntoEntradaIA? adjunto = CrearAdjunto(archivo, capacidades);
            if (adjunto is null)
            {
                continue;
            }

            if (archivo.Contenido!.LongLength > tamanoMaximoBytes)
            {
                alOmitirPorTamano?.Invoke(adjunto);
                continue;
            }

            resultado.Add(adjunto);
        }

        return resultado;
    }

    /// <summary>
    /// Devuelve todos los archivos adjuntables del turno de llegada, sin
    /// repetirlos, para los adaptadores que envian un unico bloque de contenido.
    /// </summary>
    public static IReadOnlyList<AdjuntoEntradaIA> ObtenerDelTurno(
        SolicitudIntencionContexto solicitud,
        ICapacidadesModeloIA capacidades,
        long tamanoMaximoBytes,
        Action<AdjuntoEntradaIA>? alOmitirPorTamano = null)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(capacidades);

        HashSet<ArchivoMensajeContexto> archivosAgregados = [];
        List<AdjuntoEntradaIA> resultado = [];
        foreach (MetadataEntradaContextoIA entrada in solicitud.MetadataEntradasContextoIA)
        {
            foreach (AdjuntoEntradaIA adjunto in ObtenerDeEntrada(
                solicitud,
                entrada,
                capacidades,
                tamanoMaximoBytes,
                alOmitirPorTamano))
            {
                if (archivosAgregados.Add(adjunto.Archivo))
                {
                    resultado.Add(adjunto);
                }
            }
        }

        return resultado;
    }

    /// <summary>
    /// Determina la clase de contenido a partir del tipo MIME del archivo.
    /// </summary>
    public static ClaseContenidoArchivoIA? ObtenerClaseContenido(string? tipoContenido)
    {
        if (string.IsNullOrWhiteSpace(tipoContenido))
        {
            return null;
        }

        if (tipoContenido.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            return ClaseContenidoArchivoIA.Imagen;
        }

        if (tipoContenido.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
        {
            return ClaseContenidoArchivoIA.Audio;
        }

        if (tipoContenido.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
        {
            return ClaseContenidoArchivoIA.Video;
        }

        return ClaseContenidoArchivoIA.Documento;
    }

    private static bool EsTurnoDeLlegada(
        SolicitudIntencionContexto solicitud,
        MetadataEntradaContextoIA entrada)
    {
        if (!entrada.IDProcesamientoInternoMensaje.HasValue)
        {
            return false;
        }

        HashSet<long> idsTurno = solicitud.Solicitud.IDsProcesamientosInternosMensaje.Count > 0
            ? solicitud.Solicitud.IDsProcesamientosInternosMensaje.ToHashSet()
            : [solicitud.Solicitud.IDProcesamientoInternoMensaje];

        return idsTurno.Contains(entrada.IDProcesamientoInternoMensaje.Value);
    }

    private static IReadOnlyList<ArchivoMensajeContexto> ObtenerArchivosMensaje(
        SolicitudContextoConversacion solicitud,
        long? idMensaje)
    {
        if (!idMensaje.HasValue)
        {
            return [];
        }

        if (solicitud.MensajesEntrantes.Count > 0)
        {
            MensajeEntranteContexto? mensaje = solicitud.MensajesEntrantes
                .FirstOrDefault(mensajeActual => mensajeActual.IDMensaje == idMensaje.Value);
            return mensaje?.Archivos ?? [];
        }

        return idMensaje.Value == solicitud.IDMensaje
            ? solicitud.Archivos
            : [];
    }

    private static AdjuntoEntradaIA? CrearAdjunto(
        ArchivoMensajeContexto archivo,
        ICapacidadesModeloIA capacidades)
    {
        if (archivo.Contenido is not { Length: > 0 })
        {
            return null;
        }

        if (!string.Equals(
                archivo.EstadoPreparacion,
                EstadoPreparacionArchivoConstante.Preparado,
                StringComparison.Ordinal)
            && !string.Equals(
                archivo.EstadoPreparacion,
                EstadoPreparacionArchivoConstante.EnMemoria,
                StringComparison.Ordinal))
        {
            return null;
        }

        ClaseContenidoArchivoIA? clase = ObtenerClaseContenido(archivo.TipoContenido);
        if (clase is null || !Admite(capacidades, clase.Value))
        {
            return null;
        }

        return new AdjuntoEntradaIA
        {
            Archivo = archivo,
            Clase = clase.Value
        };
    }

    /// <summary>
    /// Indica si el modelo admite como entrada la clase de contenido indicada.
    /// </summary>
    public static bool Admite(
        ICapacidadesModeloIA capacidades,
        ClaseContenidoArchivoIA clase)
    {
        ArgumentNullException.ThrowIfNull(capacidades);

        return clase switch
        {
            ClaseContenidoArchivoIA.Imagen => capacidades.Imagen,
            ClaseContenidoArchivoIA.Audio => capacidades.Audio,
            ClaseContenidoArchivoIA.Video => capacidades.Video,
            ClaseContenidoArchivoIA.Documento => capacidades.Documento,
            _ => false
        };
    }
}
