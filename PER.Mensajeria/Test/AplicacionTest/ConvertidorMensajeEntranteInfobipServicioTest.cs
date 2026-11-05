using System.Text.Json;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Core.Constante;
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
    [InlineData("TEXT", null)]
    [InlineData("LOCATION", null)]
    [InlineData("IMAGE", UrlSinExtension)]
    [InlineData("UNSUPPORTED", null)]
    [InlineData("CONTACT", null)]
    [InlineData("REACTION", null)]
    [InlineData("INTERACTIVE_BUTTON_REPLY", null)]
    [InlineData("INTERACTIVE_LIST_REPLY", null)]
    [InlineData("BUTTON", null)]
    [InlineData("INTERACTIVE_FLOW_REPLY", null)]
    [InlineData("STICKER", "https://api.infobip.com/whatsapp/1/senders/34600/media/sticker.webp")]
    [InlineData("ORDER", null)]
    [InlineData("INTERACTIVE_PAYMENT_CONFIRMATION", null)]
    [InlineData("INTERACTIVE_CALL_PERMISSION_REPLY", null)]
    [InlineData("INTERACTIVE_IN_THREAD_AUTHENTICATION_REPLY", null)]
    public void Conversion_ConContextId_DebeCopiarReferido(string tipo, string? url)
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(tipo, url);
        InboundMessageInfobip entrante = recepcion.InboundMessageInfobip;
        entrante.MessageContextInfobip = new MessageContextInfobip
        {
            Id = "555813d1-3c0c-455c-b8e4-f1d0927b3144",
            RecordCreatedAt = FechaRecepcion,
            InboundMessageInfobip = entrante
        };

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        Assert.Equal(
            "555813d1-3c0c-455c-b8e4-f1d0927b3144",
            resultado.Solicitud!.Mensaje.IdentificadorExternoMensajeReferido);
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
        WebhookReceiptInfobip recepcion = CrearRecepcion("NEW_TYPE", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("no_soportado", mensaje.TipoMensaje);
        Assert.Equal(
            "[El usuario envi\u00f3 un mensaje de tipo NEW_TYPE que no se puede procesar]",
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
        WebhookReceiptInfobip recepcion = CrearRecepcion("NEW_TYPE", url: null);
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
    public void ConversionPedido_DebeConservarProductosEnOrden()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("ORDER", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("pedido", mensaje.TipoMensaje);
        Assert.Equal("Nota del pedido", mensaje.Contenido);
        DTOPedidoMensaje pedido = Assert.IsType<DTOPedidoMensaje>(mensaje.Pedido);
        Assert.Equal("catalogo-1", pedido.IdentificadorCatalogo);
        Assert.Collection(
            pedido.Productos,
            producto =>
            {
                Assert.Equal(1, producto.Orden);
                Assert.Equal("prod-1", producto.IdentificadorProducto);
                Assert.Equal(1, producto.Cantidad);
                Assert.Equal(10000m, producto.PrecioUnitario);
                Assert.Equal("COP", producto.Moneda);
            },
            producto =>
            {
                Assert.Equal(2, producto.Orden);
                Assert.Equal("prod-2", producto.IdentificadorProducto);
                Assert.Equal(2, producto.Cantidad);
                Assert.Equal(5000m, producto.PrecioUnitario);
                Assert.Equal("COP", producto.Moneda);
            });
    }

    [Fact]
    public void ConversionPedido_SinProductos_DebeResultarError()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("ORDER", url: null);
        recepcion.InboundMessageInfobip.OrderMessageInfobip!
            .OrderProductItemsInfobip.Clear();

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.False(resultado.Convertido);
        Assert.Null(resultado.Solicitud);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
    }

    [Fact]
    public void Convertidor_TipoDesactivado_DebeSerNoSoportado()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("ORDER", url: null);
        ConvertidorMensajeEntranteInfobipServicio convertidor = CrearConvertidor(
            new ConfiguracionTiposMensajeEntrada
            {
                Desactivados = new HashSet<string>(StringComparer.Ordinal)
                {
                    TipoMensajeConstante.Pedido
                }
            });

        ResultadoConversionMensajeEntranteInfobip resultado =
            convertidor.Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal(TipoMensajeConstante.NoSoportado, mensaje.TipoMensaje);
        Assert.Equal(
            ConversionNoSoportadoInfobip.MotivoTipoDesactivado,
            Valor(mensaje, "motivo"));
        Assert.Equal("ORDER", Valor(mensaje, "tipo_proveedor"));
        Assert.Equal(TipoMensajeConstante.Pedido, Valor(mensaje, "tipo_generico"));
        Assert.Null(mensaje.Pedido);
        Assert.Empty(mensaje.Archivos);
        Assert.Equal(
            "[El usuario envi\u00f3 un mensaje de tipo ORDER (pedido), que est\u00e1 desactivado]",
            mensaje.Contenido);
    }

    [Fact]
    public void Convertidor_MedioConTipoDesactivado_DebeSerNoSoportado()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("IMAGE", UrlSinExtension);
        ConvertidorMensajeEntranteInfobipServicio convertidor = CrearConvertidor(
            new ConfiguracionTiposMensajeEntrada
            {
                Desactivados = new HashSet<string>(StringComparer.Ordinal)
                {
                    TipoMensajeConstante.Imagen
                }
            });

        ResultadoConversionMensajeEntranteInfobip resultado =
            convertidor.Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal(TipoMensajeConstante.NoSoportado, mensaje.TipoMensaje);
        Assert.Equal(TipoMensajeConstante.Imagen, Valor(mensaje, "tipo_generico"));
        Assert.Equal("IMAGE", Valor(mensaje, "tipo_proveedor"));
        Assert.Empty(mensaje.Archivos);
    }

    [Fact]
    public void Convertidor_SinDesactivados_DebeConvertirNormal()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("ORDER", url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        Assert.Equal(
            TipoMensajeConstante.Pedido,
            resultado.Solicitud!.Mensaje.TipoMensaje);
        Assert.NotNull(resultado.Solicitud.Mensaje.Pedido);
    }

    [Fact]
    public void ConversionConfirmacionPago_DebeCalcularImporte()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(
            "INTERACTIVE_PAYMENT_CONFIRMATION",
            url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("confirmacion_pago", mensaje.TipoMensaje);
        DTOConfirmacionPagoMensaje pago =
            Assert.IsType<DTOConfirmacionPagoMensaje>(mensaje.ConfirmacionPago);
        Assert.Equal(25000m, pago.Importe);
        Assert.Equal("COP", pago.Moneda);
        Assert.Equal("captured", pago.Estado);
        Assert.Equal("R-123", pago.Referencia);
        Assert.Equal("P-123", pago.IdentificadorPago);
        Assert.Equal("T-123", pago.IdentificadorTransaccion);
        Assert.Equal("CARDS", pago.TipoTransaccion);
        Assert.Contains("25000", mensaje.Contenido);
        Assert.Contains("COP", mensaje.Contenido);
        Assert.Contains("R-123", mensaje.Contenido);
    }

    [Fact]
    public void ConversionConfirmacionPago_OffsetCero_DebeResultarError()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(
            "INTERACTIVE_PAYMENT_CONFIRMATION",
            url: null);
        recepcion.InboundMessageInfobip.PaymentConfirmationMessageInfobip!.Offset = 0;

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.False(resultado.Convertido);
        Assert.Null(resultado.Solicitud);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
    }

    [Fact]
    public void ConversionPermisoLlamada_DebeGuardarRespuestaYExpiracion()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(
            "INTERACTIVE_CALL_PERMISSION_REPLY",
            url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("permiso_llamada", mensaje.TipoMensaje);
        Assert.Equal("accept", mensaje.Contenido);
        DTOPermisoLlamadaMensaje permiso =
            Assert.IsType<DTOPermisoLlamadaMensaje>(mensaje.PermisoLlamada);
        Assert.Equal("accept", permiso.Respuesta);
        Assert.Equal(FechaRecepcion.AddHours(1), permiso.FechaExpiracion);
    }

    [Fact]
    public void ConversionAutenticacion_DebeGuardarEstadoYHash()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(
            "INTERACTIVE_IN_THREAD_AUTHENTICATION_REPLY",
            url: null);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("autenticacion", mensaje.TipoMensaje);
        DTOAutenticacionMensaje autenticacion =
            Assert.IsType<DTOAutenticacionMensaje>(mensaje.Autenticacion);
        Assert.Equal("verified", autenticacion.Estado);
        Assert.Equal("hash-secreto", autenticacion.HashPasskey);
        Assert.Equal("verified", mensaje.Contenido);
        Assert.DoesNotContain("hash-secreto", mensaje.Contenido);
    }

    [Theory]
    [InlineData("TEXT", "texto")]
    [InlineData("LOCATION", "ubicacion")]
    [InlineData("IMAGE", "imagen")]
    [InlineData("DOCUMENT", "documento")]
    [InlineData("AUDIO", "audio")]
    [InlineData("VIDEO", "video")]
    [InlineData("VOICE", "audio")]
    [InlineData("CONTACT", "contacto")]
    [InlineData("INFECTED_CONTENT", "no_soportado")]
    [InlineData("BUTTON", "respuesta_interactiva")]
    [InlineData("STICKER", "sticker")]
    [InlineData("INTERACTIVE_BUTTON_REPLY", "respuesta_interactiva")]
    [InlineData("INTERACTIVE_LIST_REPLY", "respuesta_interactiva")]
    [InlineData("INTERACTIVE_FLOW_REPLY", "formulario")]
    [InlineData("INTERACTIVE_PAYMENT_CONFIRMATION", "confirmacion_pago")]
    [InlineData("INTERACTIVE_CALL_PERMISSION_REPLY", "permiso_llamada")]
    [InlineData("INTERACTIVE_IN_THREAD_AUTHENTICATION_REPLY", "autenticacion")]
    [InlineData("ORDER", "pedido")]
    [InlineData("REACTION", "reaccion")]
    [InlineData("UNSUPPORTED", "no_soportado")]
    public void Convertidor_TodosLosTiposInfobip_DebenTenerEstrategia(
        string tipoInfobip,
        string tipoMensajeEsperado)
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(
            tipoInfobip,
            UrlSinExtension);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        Assert.Equal(
            tipoMensajeEsperado,
            resultado.Solicitud!.Mensaje.TipoMensaje);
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

    private static ConvertidorMensajeEntranteInfobipServicio CrearConvertidor(
        ConfiguracionTiposMensajeEntrada? configuracion = null)
    {
        return new ConvertidorMensajeEntranteInfobipServicio(
        [
            new ConversionTextoInfobip(),
            new ConversionUbicacionInfobip(),
            new ConversionMedioInfobip(),
            new ConversionContactoInfobip(),
            new ConversionReaccionInfobip(),
            new ConversionRespuestaInteractivaInfobip(),
            new ConversionFormularioInfobip(),
            new ConversionStickerInfobip(),
            new ConversionPedidoInfobip(),
            new ConversionConfirmacionPagoInfobip(),
            new ConversionPermisoLlamadaInfobip(),
            new ConversionAutenticacionInfobip(),
            new ConversionNoSoportadoInfobip()
        ], configuracion);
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
                ContactMessageInfobip contactos = new()
                {
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                contactos.SharedContactsInfobip.Add(new SharedContactInfobip
                {
                    ContactIndex = 0,
                    FirstName = "Ana",
                    LastName = "Perez",
                    FormattedName = "Ana Perez",
                    RecordCreatedAt = FechaRecepcion,
                    ContactMessageInfobip = contactos
                });
                mensaje.ContactMessageInfobip = contactos;
                break;
            case "REACTION":
                mensaje.ReactionMessageInfobip = new ReactionMessageInfobip
                {
                    Emoji = "\U0001F44D",
                    Action = "ADDED",
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "INTERACTIVE_BUTTON_REPLY":
                mensaje.InteractiveButtonReplyMessageInfobip =
                    new InteractiveButtonReplyMessageInfobip
                    {
                        Id = "boton-1",
                        Title = "Si",
                        RecordCreatedAt = FechaRecepcion,
                        InboundMessageInfobip = mensaje
                    };
                break;
            case "INTERACTIVE_LIST_REPLY":
                mensaje.InteractiveListReplyMessageInfobip =
                    new InteractiveListReplyMessageInfobip
                    {
                        Id = "lista-1",
                        Title = "Opcion uno",
                        Description = "Descripcion de la opcion",
                        RecordCreatedAt = FechaRecepcion,
                        InboundMessageInfobip = mensaje
                    };
                break;
            case "BUTTON":
                mensaje.ButtonMessageInfobip = new ButtonMessageInfobip
                {
                    Text = "Si",
                    Payload = "payload-1",
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "INTERACTIVE_FLOW_REPLY":
                FlowReplyMessageInfobip formulario = new()
                {
                    Text = "Formulario enviado",
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                formulario.FlowResponseNodesInfobip.Add(new FlowResponseNodeInfobip
                {
                    Key = "nombre",
                    NodeType = "STRING",
                    TextValue = "Ana",
                    RecordCreatedAt = FechaRecepcion,
                    FlowReplyMessageInfobip = formulario
                });
                mensaje.FlowReplyMessageInfobip = formulario;
                break;
            case "STICKER":
                mensaje.StickerMessageInfobip = new StickerMessageInfobip
                {
                    Url = url!,
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "ORDER":
                OrderMessageInfobip pedido = new()
                {
                    CatalogId = "catalogo-1",
                    Text = "Nota del pedido",
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                pedido.OrderProductItemsInfobip.Add(new OrderProductItemInfobip
                {
                    ProductItemIndex = 1,
                    ProductRetailerId = "prod-2",
                    Quantity = 2,
                    ItemPrice = 5000m,
                    Currency = "COP",
                    RecordCreatedAt = FechaRecepcion,
                    OrderMessageInfobip = pedido
                });
                pedido.OrderProductItemsInfobip.Add(new OrderProductItemInfobip
                {
                    ProductItemIndex = 0,
                    ProductRetailerId = "prod-1",
                    Quantity = 1,
                    ItemPrice = 10000m,
                    Currency = "COP",
                    RecordCreatedAt = FechaRecepcion,
                    OrderMessageInfobip = pedido
                });
                mensaje.OrderMessageInfobip = pedido;
                break;
            case "INTERACTIVE_PAYMENT_CONFIRMATION":
                mensaje.PaymentConfirmationMessageInfobip =
                    new PaymentConfirmationMessageInfobip
                    {
                        ReferenceId = "R-123",
                        PaymentId = "P-123",
                        Status = "captured",
                        Currency = "COP",
                        Value = 2500000,
                        Offset = 100,
                        TransactionId = "T-123",
                        TransactionType = "CARDS",
                        RecordCreatedAt = FechaRecepcion,
                        InboundMessageInfobip = mensaje
                    };
                break;
            case "INTERACTIVE_CALL_PERMISSION_REPLY":
                mensaje.CallPermissionReplyMessageInfobip =
                    new CallPermissionReplyMessageInfobip
                    {
                        Response = "accept",
                        ExpirationTimestamp = FechaRecepcion.AddHours(1),
                        RecordCreatedAt = FechaRecepcion,
                        InboundMessageInfobip = mensaje
                    };
                break;
            case "INTERACTIVE_IN_THREAD_AUTHENTICATION_REPLY":
                mensaje.InThreadAuthenticationReplyMessageInfobip =
                    new InThreadAuthenticationReplyMessageInfobip
                    {
                        Status = "verified",
                        BusinessScopedPasskeyHash = "hash-secreto",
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
