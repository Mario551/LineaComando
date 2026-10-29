using System.Text.Json;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;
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
            CrearConvertidor().Convertir(recepcion);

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
            CrearConvertidor().Convertir(recepcion);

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
            CrearConvertidor().Convertir(recepcion);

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
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOArchivoMensaje archivo = Assert.Single(resultado.Solicitud!.Mensaje.Archivos);
        Assert.Equal("image/jpeg", archivo.TipoContenido);
    }

    [Fact]
    public void Convertir_Texto_DebeConservarContenido()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("TEXT", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        Assert.Equal("texto", resultado.Solicitud!.Mensaje.TipoMensaje);
        Assert.Equal("Prueba de texto", resultado.Solicitud.Mensaje.Contenido);
        Assert.Empty(resultado.Solicitud.Mensaje.Archivos);
        Assert.Empty(resultado.Solicitud.Mensaje.DatosProveedor);
    }

    [Fact]
    public void Convertir_Ubicacion_DebeConservarCoordenadas()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("LOCATION", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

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
            CrearConvertidor().Convertir(recepcion);

        Assert.False(resultado.Convertido);
        Assert.Null(resultado.Solicitud);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
    }

    [Fact]
    public void Convertir_TipoSinConversion_DebeSerNoSoportado()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("CONTACT", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("no_soportado", mensaje.TipoMensaje);
        Assert.Equal(
            "[El usuario envi\u00f3 un mensaje de tipo CONTACT que no se puede procesar]",
            mensaje.Contenido);
        Assert.Equal("sin_estrategia", Valor(mensaje, "motivo"));
        Assert.Equal(
            recepcion.RecordId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Valor(mensaje, "id_recepcion_infobip"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConversionUbicacion_SinCoordenadas_DebeResultarError(bool conDetalleSinCoordenadas)
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("LOCATION", url: null);
        recepcion.InboundMessageInfobip.LocationMessageInfobip =
            conDetalleSinCoordenadas
                ? new LocationMessageInfobip
                {
                    Latitude = 0,
                    Longitude = 0,
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = recepcion.InboundMessageInfobip
                }
                : null;

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.False(resultado.Convertido);
        Assert.Null(resultado.Solicitud);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
    }

    [Fact]
    public void ConversionMedio_SinUrl_DebeResultarError()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("IMAGE", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.False(resultado.Convertido);
        Assert.Null(resultado.Solicitud);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
    }

    [Fact]
    public void ConversionNoSoportado_Unsupported_DebeGuardarAvisoYDatos()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("UNSUPPORTED", url: null);
        recepcion.Name = "Ana Perez";

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("no_soportado", mensaje.TipoMensaje);
        Assert.Equal(
            "[El usuario envi\u00f3 un mensaje de tipo UNSUPPORTED que no se puede procesar]",
            mensaje.Contenido);
        Assert.Equal("infobip", Valor(mensaje, "proveedor"));
        Assert.Equal("UNSUPPORTED", Valor(mensaje, "tipo_proveedor"));
        Assert.Equal("no_soportado_por_whatsapp", Valor(mensaje, "motivo"));
        Assert.Equal("Ana Perez", Valor(mensaje, "nombre_remitente"));
        Assert.Equal(recepcion.To, Valor(mensaje, "destinatario"));
        Assert.Equal(
            recepcion.RecordId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Valor(mensaje, "id_recepcion_infobip"));
    }

    [Fact]
    public void ConversionNoSoportado_InfectedContent_DebeAvisarBloqueo()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("INFECTED_CONTENT", url: null);
        recepcion.InboundMessageInfobip.InfectedContentMessageInfobip =
            new InfectedContentMessageInfobip
            {
                Malware = "EICAR-Test-File",
                RecordCreatedAt = FechaRecepcion,
                InboundMessageInfobip = recepcion.InboundMessageInfobip
            };

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("no_soportado", mensaje.TipoMensaje);
        Assert.Contains("bloqueado", mensaje.Contenido);
        Assert.Contains("malware", mensaje.Contenido);
        Assert.Equal("contenido_infectado", Valor(mensaje, "motivo"));
        Assert.Equal("EICAR-Test-File", Valor(mensaje, "contenido.Malware"));
    }

    [Fact]
    public void ConversionNoSoportado_ConReferralYContexto_DebeIncluirlos()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("CONTACT", url: null);
        InboundMessageInfobip entrante = recepcion.InboundMessageInfobip;
        entrante.MessageContextInfobip = new MessageContextInfobip
        {
            Id = "wamid.citado",
            RecordCreatedAt = FechaRecepcion,
            InboundMessageInfobip = entrante
        };
        entrante.MessageReferralInfobip = new MessageReferralInfobip
        {
            SourceType = "ad",
            SourceId = "120210000000000001",
            SourceUrl = "https://fb.me/abc",
            Headline = "Promocion",
            Body = "Aprovecha",
            Type = "image",
            Url = "https://cdn.infobip.com/anuncio.jpg",
            CtwaClickId = "click-1",
            RecordCreatedAt = FechaRecepcion,
            InboundMessageInfobip = entrante
        };

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("wamid.citado", Valor(mensaje, "mensaje_citado"));
        Assert.Equal("ad", Valor(mensaje, "referral.sourceType"));
        Assert.Equal("120210000000000001", Valor(mensaje, "referral.sourceId"));
        Assert.Equal("https://fb.me/abc", Valor(mensaje, "referral.sourceUrl"));
        Assert.Equal("Promocion", Valor(mensaje, "referral.headline"));
        Assert.Equal("Aprovecha", Valor(mensaje, "referral.body"));
        Assert.Equal("image", Valor(mensaje, "referral.type"));
        Assert.Equal("https://cdn.infobip.com/anuncio.jpg", Valor(mensaje, "referral.url"));
        Assert.Equal("click-1", Valor(mensaje, "referral.ctwaClickId"));
    }

    [Fact]
    public void Convertidor_TipoRegistrado_DebeDelegarEnSuEstrategia()
    {
        EstrategiaEspiaTexto texto = new();
        EstrategiaEspiaUbicacion ubicacion = new();
        ConvertidorMensajeEntranteInfobipServicio convertidor = new(
            [texto, ubicacion, new ConversionNoSoportadoInfobip()]);

        ResultadoConversionMensajeEntranteInfobip resultado =
            convertidor.Convertir(CrearRecepcion("TEXT", url: null));

        Assert.True(resultado.Convertido, resultado.Error);
        Assert.Equal(1, texto.Llamadas);
        Assert.Equal(0, ubicacion.Llamadas);
    }

    [Fact]
    public void Convertidor_TipoSinEstrategia_DebeUsarPorDefecto()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("NEW_TYPE", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("no_soportado", mensaje.TipoMensaje);
        Assert.Equal("NEW_TYPE", Valor(mensaje, "tipo_proveedor"));
        Assert.Equal("sin_estrategia", Valor(mensaje, "motivo"));
        Assert.Equal(
            "[El usuario envi\u00f3 un mensaje de tipo NEW_TYPE que no se puede procesar]",
            mensaje.Contenido);
    }

    [Fact]
    public void Convertidor_TipoDuplicado_DebeLanzarAlConstruir()
    {
        InvalidOperationException excepcion = Assert.Throws<InvalidOperationException>(() =>
            new ConvertidorMensajeEntranteInfobipServicio(
            [
                new EstrategiaEspiaTexto(),
                new EstrategiaEspiaDuplicada(),
                new ConversionNoSoportadoInfobip()
            ]));

        Assert.Contains("TEXT", excepcion.Message);
        Assert.Contains(nameof(EstrategiaEspiaTexto), excepcion.Message);
        Assert.Contains(nameof(EstrategiaEspiaDuplicada), excepcion.Message);
    }

    [Fact]
    public void Convertidor_TodoMimeProducible_DebeExistirEnCatalogo()
    {
        IEnumerable<string> mimes = ConversionMedioInfobip.TiposContenido.Values
            .Concat(ConversionMedioInfobip.MimePorDefecto.Values)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (string mime in mimes)
        {
            Assert.True(
                CatalogoTiposContenidoArchivo.Contiene(mime),
                $"El MIME '{mime}' no pertenece al catalogo de tipos de contenido.");
        }
    }

    private static ConvertidorMensajeEntranteInfobipServicio CrearConvertidor()
    {
        return new ConvertidorMensajeEntranteInfobipServicio(
        [
            new ConversionTextoInfobip(),
            new ConversionUbicacionInfobip(),
            new ConversionMedioInfobip(),
            new ConversionNoSoportadoInfobip()
        ]);
    }

    private static string? Valor(DTOMensajeEntrante mensaje, string clave)
    {
        return mensaje.DatosProveedor
            .FirstOrDefault(dato => dato.Clave == clave)?.Valor;
    }

    private static WebhookReceiptInfobip CrearRecepcion(string tipo, string? url)
    {
        WebhookReceiptInfobip recepcion = new()
        {
            RecordId = 77,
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
            case "UNSUPPORTED":
                mensaje.UnsupportedMessageInfobip = new UnsupportedMessageInfobip
                {
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
        }

        return recepcion;
    }

    private class EstrategiaEspia : IEstrategiaConversionMensajeInfobip
    {
        public EstrategiaEspia(params string[] tipos)
        {
            TiposInfobip = tipos;
        }

        public IReadOnlyCollection<string> TiposInfobip { get; }

        public int Llamadas { get; private set; }

        public ResultadoConversionMensajeEntranteInfobip Convertir(
            WebhookReceiptInfobip recepcion)
        {
            Llamadas++;
            return ResultadoConversionMensajeEntranteInfobip.Exito(
                new DTORegistrarMensajeEntranteSolicitud
                {
                    Mensaje = new DTOMensajeEntrante { TipoMensaje = "espia" }
                });
        }
    }

    private sealed class EstrategiaEspiaTexto : EstrategiaEspia
    {
        public EstrategiaEspiaTexto() : base("TEXT")
        {
        }
    }

    private sealed class EstrategiaEspiaUbicacion : EstrategiaEspia
    {
        public EstrategiaEspiaUbicacion() : base("LOCATION")
        {
        }
    }

    private sealed class EstrategiaEspiaDuplicada : EstrategiaEspia
    {
        public EstrategiaEspiaDuplicada() : base("TEXT")
        {
        }
    }
}
