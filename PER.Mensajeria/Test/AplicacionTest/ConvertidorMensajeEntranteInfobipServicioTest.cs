using System.Text.Json;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo;
using PER.Mensajeria.Entidad.Catalogos;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace AplicacionTest;

public class ConvertidorMensajeEntranteInfobipServicioTest
{
    private const string UrlSinExtension =
        "https://api.infobip.com/whatsapp/1/senders/34600/media/abc123";
    private const string MimeDocx =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private static readonly DateTime FechaRecepcion =
        new(2026, 8, 4, 22, 17, 49, DateTimeKind.Unspecified);

    [Theory]
    [InlineData("IMAGE", "image/jpeg", "imagen")]
    [InlineData("VIDEO", "video/mp4", "video")]
    [InlineData("VOICE", "audio/ogg", "audio")]
    [InlineData("AUDIO", "application/octet-stream", "audio")]
    [InlineData("DOCUMENT", "application/octet-stream", "documento")]
    public void Convertir_MedioSinExtension_DebeUsarMimePorDefecto(
        string tipoInfobip,
        string mimeEsperado,
        string tipoMensajeEsperado)
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(tipoInfobip, UrlSinExtension);

        ResultadoConversionMensajeEntranteInfobip resultado =
            new ConvertidorMensajeEntranteInfobipServicio().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTORegistrarMensajeEntranteSolicitud solicitud = Assert.IsType<DTORegistrarMensajeEntranteSolicitud>(
            resultado.Solicitud);
        Assert.Equal(tipoMensajeEsperado, solicitud.Mensaje.TipoMensaje);
        DTOArchivoMensaje archivo = Assert.Single(solicitud.Mensaje.Archivos);
        Assert.Equal(mimeEsperado, archivo.TipoContenido);
        Assert.Equal(UrlSinExtension, archivo.UbicacionArchivo);
        Assert.Equal("infobip", archivo.ProveedorAlmacenamiento);
        Assert.Equal(recepcion.MessageId, archivo.IdentificadorExternoArchivo);
    }

    [Theory]
    [InlineData("IMAGE", "https://api.infobip.com/whatsapp/1/senders/34600/media/abc.png", "image/png")]
    [InlineData(
        "DOCUMENT",
        "https://api.infobip.com/whatsapp/1/senders/34600/media/abc.docx",
        MimeDocx)]
    public void Convertir_ExtensionCoherente_DebeUsarMimeDeExtension(
        string tipoInfobip,
        string url,
        string mimeEsperado)
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(tipoInfobip, url);

        ResultadoConversionMensajeEntranteInfobip resultado =
            new ConvertidorMensajeEntranteInfobipServicio().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOArchivoMensaje archivo = Assert.Single(resultado.Solicitud!.Mensaje.Archivos);
        Assert.Equal(mimeEsperado, archivo.TipoContenido);
    }

    [Fact]
    public void Convertir_ExtensionIncoherente_DebeUsarMimePorDefecto()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(
            "IMAGE",
            "https://api.infobip.com/whatsapp/1/senders/34600/media/abc.pdf");

        ResultadoConversionMensajeEntranteInfobip resultado =
            new ConvertidorMensajeEntranteInfobipServicio().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOArchivoMensaje archivo = Assert.Single(resultado.Solicitud!.Mensaje.Archivos);
        Assert.Equal("image/jpeg", archivo.TipoContenido);
    }

    [Fact]
    public void Convertir_ExtensionDesconocida_DebeUsarMimePorDefecto()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(
            "IMAGE",
            "https://api.infobip.com/whatsapp/1/senders/34600/media/abc.xyz");

        ResultadoConversionMensajeEntranteInfobip resultado =
            new ConvertidorMensajeEntranteInfobipServicio().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOArchivoMensaje archivo = Assert.Single(resultado.Solicitud!.Mensaje.Archivos);
        Assert.Equal("image/jpeg", archivo.TipoContenido);
    }

    [Fact]
    public void Convertir_Texto_DebeConservarContenido()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("TEXT", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            new ConvertidorMensajeEntranteInfobipServicio().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        Assert.Equal("texto", resultado.Solicitud!.Mensaje.TipoMensaje);
        Assert.Equal("Prueba de texto", resultado.Solicitud.Mensaje.Contenido);
        Assert.Empty(resultado.Solicitud.Mensaje.Archivos);
    }

    [Fact]
    public void Convertir_Ubicacion_DebeConservarCoordenadas()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("LOCATION", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            new ConvertidorMensajeEntranteInfobipServicio().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        Assert.Equal("ubicacion", resultado.Solicitud!.Mensaje.TipoMensaje);
        using JsonDocument contenido = JsonDocument.Parse(
            Assert.IsType<string>(resultado.Solicitud.Mensaje.Contenido));
        Assert.Equal(4.6512, contenido.RootElement.GetProperty("Latitude").GetDouble());
        Assert.Equal(-74.0651, contenido.RootElement.GetProperty("Longitude").GetDouble());
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-es-una-url")]
    public void Convertir_UrlInvalida_DebeResultarError(string url)
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("IMAGE", url);

        ResultadoConversionMensajeEntranteInfobip resultado =
            new ConvertidorMensajeEntranteInfobipServicio().Convertir(recepcion);

        Assert.False(resultado.Convertido);
        Assert.Null(resultado.Solicitud);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
    }

    [Fact]
    public void Convertir_TipoSinConversion_DebeResultarError()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("CONTACT", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            new ConvertidorMensajeEntranteInfobipServicio().Convertir(recepcion);

        Assert.False(resultado.Convertido);
        Assert.Null(resultado.Solicitud);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
    }

    [Fact]
    public void Convertidor_TodoMimeProducible_DebeExistirEnCatalogo()
    {
        IEnumerable<string> mimes = ConvertidorMensajeEntranteInfobipServicio.TiposContenido.Values
            .Concat(ConvertidorMensajeEntranteInfobipServicio.MimePorDefecto.Values)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (string mime in mimes)
        {
            Assert.True(
                CatalogoTiposContenidoArchivo.Contiene(mime),
                $"El MIME '{mime}' no pertenece al catalogo de tipos de contenido.");
        }
    }

    private static WebhookReceiptInfobip CrearRecepcion(string tipo, string? url)
    {
        WebhookReceiptInfobip recepcion = new()
        {
            From = "573163432479",
            To = "573213155912",
            IntegrationType = "WHATSAPP",
            ReceivedAt = FechaRecepcion,
            MessageId = $"message-{tipo.ToLowerInvariant()}",
            RecordCreatedAt = FechaRecepcion
        };

        InboundMessageInfobip mensaje = new()
        {
            Type = tipo,
            RecordCreatedAt = FechaRecepcion,
            WebhookReceiptInfobip = recepcion
        };
        recepcion.InboundMessageInfobip = mensaje;

        switch (tipo)
        {
            case "TEXT":
                mensaje.TextMessageInfobip = new TextMessageInfobip
                {
                    Text = "Prueba de texto",
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "LOCATION":
                mensaje.LocationMessageInfobip = new LocationMessageInfobip
                {
                    Latitude = 4.6512,
                    Longitude = -74.0651,
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "IMAGE":
                mensaje.ImageMessageInfobip = new ImageMessageInfobip
                {
                    Url = url!,
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "DOCUMENT":
                mensaje.DocumentMessageInfobip = new DocumentMessageInfobip
                {
                    Url = url!,
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "AUDIO":
                mensaje.AudioMessageInfobip = new AudioMessageInfobip
                {
                    Url = url!,
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "VOICE":
                mensaje.VoiceMessageInfobip = new VoiceMessageInfobip
                {
                    Url = url!,
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "VIDEO":
                mensaje.VideoMessageInfobip = new VideoMessageInfobip
                {
                    Url = url!,
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "CONTACT":
                mensaje.ContactMessageInfobip = new ContactMessageInfobip
                {
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
        }

        return recepcion;
    }
}
