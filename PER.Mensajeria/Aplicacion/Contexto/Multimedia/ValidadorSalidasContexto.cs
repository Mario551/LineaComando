using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;
using PER.Mensajeria.Core.Multimedia;

namespace PER.Mensajeria.Aplicacion.Contexto.Multimedia;

/// <summary>Los mensajes válidos llevan la referencia del elemento, nunca la URL.</summary>
public sealed class ValidadorSalidasContexto : IValidadorSalidasContexto
{
    public const string TipoEntradaResultadoComando = "resultado_comando";

    public const int LongitudMaximaPie = 1024;

    private const string TipoMensajeMultimedia =
        EstrategiaLecturaMultimediaMensajeSaliente.TipoMensajeMultimedia;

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

            if (YaNoVigente(encontrado.Elemento.VigenteHasta))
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

    /// <summary>Pie del host y después comentario de la IA; si se pasa de LongitudMaximaPie solo se recorta el comentario.</summary>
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
            && vigenteHasta.Value <= timeProvider.GetUtcNow();
    }

    private MensajeSalienteContexto Transformar(
        MensajeSalienteContexto mensaje,
        ElementoEncontrado encontrado)
    {
        ElementoMultimediaContexto elemento = encontrado.Elemento;
        string proveedor = string.IsNullOrWhiteSpace(elemento.Proveedor)
            ? registroProveedores.Predeterminado ?? string.Empty
            : elemento.Proveedor;

        return new MensajeSalienteContexto
        {
            TipoMensaje = elemento.TipoMensaje,
            TelefonoOrigen = mensaje.TelefonoOrigen,
            TelefonoDestino = mensaje.TelefonoDestino,
            Contenido = ArmarPie(elemento.Pie, mensaje.ComentarioMultimedia),
            FechaMensaje = mensaje.FechaMensaje,
            Archivos =
            [
                new ArchivoMensajeContexto
                {
                    NombreArchivo = elemento.NombreArchivo,
                    TipoContenido = elemento.Mime,
                    TamanoBytes = elemento.TamanoBytes,
                    UbicacionArchivo = elemento.Clave,
                    ProveedorAlmacenamiento = proveedor,
                    IdentificadorExternoArchivo =
                        $"{encontrado.IDEntrada}:{elemento.Identificador}"
                }
            ]
        };
    }

    /// <summary>Con identificadores repetidos gana el resultado más reciente.</summary>
    private static Dictionary<string, ElementoEncontrado> IndexarElementos(
        IReadOnlyList<MetadataEntradaContextoIA> entradasContexto)
    {
        Dictionary<string, ElementoEncontrado> indice = new(StringComparer.Ordinal);

        foreach (MetadataEntradaContextoIA entrada in entradasContexto
                     .Where(entrada => entrada.IDTipoEntradaContextoIA == TipoEntradaResultadoComando)
                     .OrderBy(entrada => entrada.Orden)
                     .ThenBy(entrada => entrada.ID))
        {
            if (entrada.ElementosMultimedia is null || entrada.ElementosMultimedia.Count == 0)
            {
                continue;
            }

            foreach (ElementoMultimediaContexto elemento in entrada.ElementosMultimedia
                         .OrderBy(elemento => elemento.Orden))
            {
                indice[elemento.Identificador] = new ElementoEncontrado(
                    elemento,
                    entrada.ID);
            }
        }

        return indice;
    }

    private sealed record ElementoEncontrado(
        ElementoMultimediaContexto Elemento,
        long IDEntrada);
}
