namespace PER.Mensajeria.Aplicacion.Contexto;

using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.Catalogos;

public enum ClaseContenidoArchivoIA
{
    Imagen,
    Audio,
    Video,
    Documento
}

public sealed class AdjuntoEntradaIA
{
    public required ArchivoMensajeContexto Archivo { get; init; }

    public required ClaseContenidoArchivoIA Clase { get; init; }
}

/// <summary>Solo archivos con contenido en memoria, de un tipo que admite el modelo y dentro del límite.</summary>
public static class SeleccionAdjuntosEntradaIA
{
    public const long TamanoMaximoBytesPorDefecto = 20L * 1024 * 1024;

    /// <summary>En turnos posteriores al de llegada no devuelve nada.</summary>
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

        if (entrada.IDRolContextoIA != RolContextoIAConstante.Usuario
            || entrada.IDTipoEntradaContextoIA != TipoEntradaContextoIAConstante.MensajeEntrada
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

    /// <summary>Sin repetir, para los adaptadores que envían un único bloque de contenido.</summary>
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
