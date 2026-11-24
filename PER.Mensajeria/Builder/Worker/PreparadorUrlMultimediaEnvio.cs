using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Builder.Worker;

public sealed class PreparadorUrlMultimediaEnvio : IPreparadorUrlMultimediaEnvio
{
    public const string NombreClienteHttp = "per.mensajeria.multimedia.url";

    public static readonly TimeSpan TiempoMaximoVerificacion = TimeSpan.FromSeconds(5);

    /// <summary>Vigencia mínima que debe quedarle a una URL para usarla.</summary>
    public static readonly TimeSpan MargenCaducidad = TimeSpan.FromMinutes(2);

    /// <summary>Límites de WhatsApp.</summary>
    public const long LimiteBytesImagen = 5L * 1024 * 1024;

    public const long LimiteBytesVideo = 16L * 1024 * 1024;

    public const long LimiteBytesDocumento = 100L * 1024 * 1024;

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

    /// <summary>Incluye cualquier mensaje que lleve archivos.</summary>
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
        List<DTOArchivoMensaje> archivosPreparados = new(mensaje.Mensaje.Archivos.Count);

        foreach (DTOArchivoMensaje archivo in mensaje.Mensaje.Archivos)
        {
            string? nombreProveedor = ObtenerProveedor(archivo.ProveedorAlmacenamiento);
            if (nombreProveedor is null)
            {
                archivosPreparados.Add(archivo);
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

            archivosPreparados.Add(CopiarConUbicacion(archivo, url.Url!));
        }

        return ResultadoPreparacionUrlMultimedia.Valida(CopiarConArchivos(mensaje, archivosPreparados));
    }

    private static DTOArchivoMensaje CopiarConUbicacion(DTOArchivoMensaje archivo, string ubicacion)
    {
        return new DTOArchivoMensaje
        {
            NombreArchivo = archivo.NombreArchivo,
            TipoContenido = archivo.TipoContenido,
            TamanoBytes = archivo.TamanoBytes,
            UbicacionArchivo = ubicacion,
            ProveedorAlmacenamiento = archivo.ProveedorAlmacenamiento,
            IdentificadorExternoArchivo = archivo.IdentificadorExternoArchivo
        };
    }

    private static DTOEnvioMensajePendiente CopiarConArchivos(
        DTOEnvioMensajePendiente mensaje,
        List<DTOArchivoMensaje> archivos)
    {
        DTOMensajeSaliente original = mensaje.Mensaje;
        return new DTOEnvioMensajePendiente
        {
            IDEnvioMensaje = mensaje.IDEnvioMensaje,
            Canal = mensaje.Canal,
            Cuenta = mensaje.Cuenta,
            TipoDestinatario = mensaje.TipoDestinatario,
            IdentificadorDestinatario = mensaje.IdentificadorDestinatario,
            NombreParticipante = mensaje.NombreParticipante,
            Plantilla = mensaje.Plantilla,
            Mensaje = new DTOMensajeSaliente
            {
                IDConversacion = original.IDConversacion,
                IDLineaConversacion = original.IDLineaConversacion,
                TipoMensaje = original.TipoMensaje,
                TelefonoOrigen = original.TelefonoOrigen,
                TelefonoDestino = original.TelefonoDestino,
                Contenido = original.Contenido,
                FechaMensaje = original.FechaMensaje,
                Archivos = archivos,
                Interactivo = original.Interactivo,
                Opciones = original.Opciones,
                Contactos = original.Contactos
            }
        };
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
