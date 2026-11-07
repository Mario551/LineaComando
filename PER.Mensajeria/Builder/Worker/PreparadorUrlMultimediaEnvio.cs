using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Builder.Worker;

/// <summary>
/// Prepara las URL de los archivos multimedia justo antes de enviarlos. Valida la
/// URL, su caducidad y el tamano permitido por WhatsApp y, opcionalmente, hace una
/// peticion HEAD para comprobar que el recurso existe.
/// </summary>
public sealed class PreparadorUrlMultimediaEnvio : IPreparadorUrlMultimediaEnvio
{
    /// <summary>Nombre del cliente HTTP usado para comprobar las URL.</summary>
    public const string NombreClienteHttp = "per.mensajeria.multimedia.url";

    /// <summary>Tiempo maximo de la comprobacion HEAD de una URL.</summary>
    public static readonly TimeSpan TiempoMaximoVerificacion = TimeSpan.FromSeconds(5);

    /// <summary>Margen minimo que debe quedar de vigencia a una URL antes de usarla.</summary>
    public static readonly TimeSpan MargenCaducidad = TimeSpan.FromMinutes(2);

    /// <summary>Tamano maximo de una imagen para WhatsApp.</summary>
    public const long LimiteBytesImagen = 5L * 1024 * 1024;

    /// <summary>Tamano maximo de un video para WhatsApp.</summary>
    public const long LimiteBytesVideo = 16L * 1024 * 1024;

    /// <summary>Tamano maximo de un documento para WhatsApp.</summary>
    public const long LimiteBytesDocumento = 100L * 1024 * 1024;

    /// <summary>Tamano maximo de un audio para WhatsApp.</summary>
    public const long LimiteBytesAudio = 16L * 1024 * 1024;

    private readonly IServiceScopeFactory serviceScopeFactory;
    private readonly IRegistroProveedoresUrlMultimedia registroProveedores;
    private readonly IHttpClientFactory httpClientFactory;
    private readonly ConfiguracionMultimediaComando configuracion;
    private readonly TimeProvider timeProvider;

    public PreparadorUrlMultimediaEnvio(
        IServiceScopeFactory serviceScopeFactory,
        IRegistroProveedoresUrlMultimedia registroProveedores,
        IHttpClientFactory httpClientFactory,
        ConfiguracionMultimediaComando configuracion,
        TimeProvider timeProvider)
    {
        this.serviceScopeFactory = serviceScopeFactory;
        this.registroProveedores = registroProveedores;
        this.httpClientFactory = httpClientFactory;
        this.configuracion = configuracion;
        this.timeProvider = timeProvider;
    }

    /// <summary>
    /// Indica si el mensaje puede requerir preparacion de URL. Incluye los tipos de
    /// medio y cualquier mensaje que lleve archivos.
    /// </summary>
    public static bool EsMensajeConMultimedia(DTOEnvioMensajePendiente mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        if (mensaje.Mensaje.Archivos.Count > 0)
        {
            return true;
        }

        return mensaje.Mensaje.TipoMensaje is
            TipoMensajeConstante.Imagen
            or TipoMensajeConstante.Video
            or TipoMensajeConstante.Documento
            or TipoMensajeConstante.Audio;
    }

    public async Task<ResultadoPreparacionUrlMultimedia> PrepararAsync(
        DTOEnvioMensajePendiente mensaje,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        foreach (DTOArchivoMensaje archivo in mensaje.Mensaje.Archivos)
        {
            string? nombreProveedor = ObtenerProveedor(archivo.ProveedorAlmacenamiento);
            if (nombreProveedor is null)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(archivo.UbicacionArchivo))
            {
                return ResultadoPreparacionUrlMultimedia.Fallida(
                    "El archivo multimedia no tiene una clave de referencia.");
            }

            UrlMultimedia url;
            try
            {
                await using AsyncServiceScope alcance = serviceScopeFactory.CreateAsyncScope();
                IProveedorUrlMultimedia proveedor = alcance.ServiceProvider
                    .GetRequiredKeyedService<IProveedorUrlMultimedia>(nombreProveedor);
                url = await proveedor.ObtenerUrlAsync(
                    new ReferenciaMultimedia
                    {
                        Proveedor = nombreProveedor,
                        Clave = archivo.UbicacionArchivo
                    },
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                return ResultadoPreparacionUrlMultimedia.Fallida(
                    $"No se pudo obtener la URL del proveedor '{nombreProveedor}': {excepcion.Message}");
            }

            string? errorUrl = await ValidarAsync(
                mensaje,
                archivo,
                url,
                cancellationToken);
            if (errorUrl is not null)
            {
                return ResultadoPreparacionUrlMultimedia.Fallida(errorUrl);
            }

            archivo.UbicacionArchivo = url.Url!;
        }

        return ResultadoPreparacionUrlMultimedia.Valida();
    }

    private string? ObtenerProveedor(string proveedorAlmacenamiento)
    {
        if (registroProveedores.Existe(proveedorAlmacenamiento))
        {
            return proveedorAlmacenamiento;
        }

        if (string.IsNullOrWhiteSpace(proveedorAlmacenamiento))
        {
            return registroProveedores.Predeterminado;
        }

        return null;
    }

    private async Task<string?> ValidarAsync(
        DTOEnvioMensajePendiente mensaje,
        DTOArchivoMensaje archivo,
        UrlMultimedia url,
        CancellationToken cancellationToken)
    {
        if (url is null || !url.Disponible)
        {
            string motivo = string.IsNullOrWhiteSpace(url?.Motivo)
                ? "El proveedor no devolvio una URL disponible."
                : url.Motivo;
            return $"La URL del archivo no esta disponible: {motivo}";
        }

        if (string.IsNullOrWhiteSpace(url.Url)
            || !Uri.TryCreate(url.Url, UriKind.Absolute, out Uri? uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            return $"La URL del archivo debe ser absoluta y usar HTTPS: '{url.Url}'.";
        }

        if (url.CaducaEn is DateTimeOffset caducaEn
            && caducaEn <= timeProvider.GetLocalNow() + MargenCaducidad)
        {
            return "La URL del archivo caduca demasiado pronto para enviarla.";
        }

        long? limite = ObtenerLimiteBytes(mensaje.Mensaje.TipoMensaje, archivo.TipoContenido);
        if (limite is long maximo
            && url.TamanoBytes is long tamano
            && tamano > maximo)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"El archivo pesa {tamano} bytes y supera el limite de {maximo} bytes para '{mensaje.Mensaje.TipoMensaje}'.");
        }

        if (configuracion.VerificarUrlAntesDeEnviar)
        {
            string? errorVerificacion = await VerificarUrlAsync(uri, cancellationToken);
            if (errorVerificacion is not null)
            {
                return errorVerificacion;
            }
        }

        return null;
    }

    private async Task<string?> VerificarUrlAsync(
        Uri uri,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpClient cliente = httpClientFactory.CreateClient(NombreClienteHttp);
            using HttpRequestMessage peticion = new(HttpMethod.Head, uri);
            using HttpResponseMessage respuesta = await cliente.SendAsync(
                peticion,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!respuesta.IsSuccessStatusCode)
            {
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"La comprobacion HEAD de la URL devolvio el estado {(int)respuesta.StatusCode}.");
            }

            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            return $"No se pudo verificar la URL con una peticion HEAD: {excepcion.Message}";
        }
    }

    private static long? ObtenerLimiteBytes(string tipoMensaje, string tipoContenido)
    {
        return tipoMensaje switch
        {
            TipoMensajeConstante.Imagen => LimiteBytesImagen,
            TipoMensajeConstante.Video => LimiteBytesVideo,
            TipoMensajeConstante.Audio => LimiteBytesAudio,
            TipoMensajeConstante.Documento => LimiteBytesDocumento,
            _ => tipoContenido.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                ? LimiteBytesImagen
                : tipoContenido.StartsWith("video/", StringComparison.OrdinalIgnoreCase)
                    ? LimiteBytesVideo
                    : tipoContenido.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
                        ? LimiteBytesAudio
                        : null
        };
    }
}
