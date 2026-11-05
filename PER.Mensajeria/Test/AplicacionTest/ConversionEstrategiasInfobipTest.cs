using PER.Mensajeria.Aplicacion.Infobip.Mapeo;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace AplicacionTest;

public class ConversionEstrategiasInfobipTest
{
    private const string UrlSticker =
        "https://api.infobip.com/whatsapp/1/senders/34600/media/sticker.webp";

    private static readonly DateTime FechaRecepcion =
        new(2026, 8, 4, 22, 17, 49, DateTimeKind.Unspecified);

    [Fact]
    public void ConversionContacto_VariosContactos_DebeConservarOrdenYDatos()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("CONTACT");
        ContactMessageInfobip contactos = mensajeDe(recepcion).ContactMessageInfobip!;
        contactos.SharedContactsInfobip.Clear();

        SharedContactInfobip segundo = CrearContacto(
            contactos,
            indice: 1,
            nombres: "Luis",
            apellidos: "Gomez",
            nombreFormateado: "Luis Gomez");
        segundo.ContactPhonesInfobip.Add(CrearTelefono(segundo, 1, "3001112233", "movil"));
        segundo.ContactPhonesInfobip.Add(CrearTelefono(segundo, 0, "6015550000", "fijo"));
        segundo.ContactEmailsInfobip.Add(CrearCorreo(segundo, 0, "luis@example.com"));

        SharedContactInfobip primero = CrearContacto(
            contactos,
            indice: 0,
            nombres: "Ana",
            apellidos: "Perez",
            nombreFormateado: "Ana Perez");
        primero.ContactPhonesInfobip.Add(CrearTelefono(primero, 0, "3100000000", "movil"));
        primero.ContactEmailsInfobip.Add(CrearCorreo(primero, 1, "ana.trabajo@example.com"));
        primero.ContactEmailsInfobip.Add(CrearCorreo(primero, 0, "ana@example.com"));

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("contacto", mensaje.TipoMensaje);
        Assert.Equal("Ana Perez, Luis Gomez", mensaje.Contenido);
        Assert.Equal(2, mensaje.Contactos.Count);

        DTOContactoMensaje primeroConvertido = mensaje.Contactos[0];
        Assert.Equal(1, primeroConvertido.Orden);
        Assert.Equal("Ana", primeroConvertido.Nombres);
        Assert.Equal("Perez", primeroConvertido.Apellidos);
        Assert.Equal(3, primeroConvertido.Datos.Count);
        Assert.Equal("telefono", primeroConvertido.Datos[0].Tipo);
        Assert.Equal("3100000000", primeroConvertido.Datos[0].Valor);
        Assert.Equal("email", primeroConvertido.Datos[1].Tipo);
        Assert.Equal("ana@example.com", primeroConvertido.Datos[1].Valor);
        Assert.Equal("ana.trabajo@example.com", primeroConvertido.Datos[2].Valor);
        Assert.Equal([1, 2, 3], primeroConvertido.Datos.Select(dato => dato.Orden));

        DTOContactoMensaje segundoConvertido = mensaje.Contactos[1];
        Assert.Equal(2, segundoConvertido.Orden);
        Assert.Equal(3, segundoConvertido.Datos.Count);
        Assert.Equal(
            ["telefono", "telefono", "email"],
            segundoConvertido.Datos.Select(dato => dato.Tipo));
        Assert.Equal(
            ["6015550000", "3001112233", "luis@example.com"],
            segundoConvertido.Datos.Select(dato => dato.Valor));
        Assert.Equal([1, 2, 3], segundoConvertido.Datos.Select(dato => dato.Orden));
    }

    [Fact]
    public void ConversionContacto_Direccion_DebeConvertirseEstructurada()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("CONTACT");
        ContactMessageInfobip contactos = mensajeDe(recepcion).ContactMessageInfobip!;
        contactos.SharedContactsInfobip.Clear();
        SharedContactInfobip contacto = CrearContacto(
            contactos,
            indice: 0,
            nombres: "Ana",
            apellidos: "Perez",
            nombreFormateado: "Ana Perez");
        contacto.ContactAddressesInfobip.Add(new ContactAddressInfobip
        {
            AddressIndex = 0,
            Street = "Calle 123 # 45-67",
            City = "Bogota",
            State = "Cundinamarca",
            Zip = "110111",
            Country = "Colombia",
            CountryCode = "CO",
            Type = "casa",
            RecordCreatedAt = FechaRecepcion,
            SharedContactInfobip = contacto
        });

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTODireccionContactoMensaje direccion = Assert.Single(
            resultado.Solicitud!.Mensaje.Contactos[0].Direcciones);
        Assert.Equal(1, direccion.Orden);
        Assert.Equal("casa", direccion.Etiqueta);
        Assert.Equal("Calle 123 # 45-67", direccion.Calle);
        Assert.Equal("Bogota", direccion.Ciudad);
        Assert.Equal("Cundinamarca", direccion.DepartamentoEstado);
        Assert.Equal("110111", direccion.CodigoPostal);
        Assert.Equal("Colombia", direccion.Pais);
        Assert.Equal("CO", direccion.CodigoPais);
    }

    [Fact]
    public void ConversionContacto_Telefono_DebeGuardarWaId()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("CONTACT");
        ContactMessageInfobip contactos = mensajeDe(recepcion).ContactMessageInfobip!;
        contactos.SharedContactsInfobip.Clear();
        SharedContactInfobip contacto = CrearContacto(
            contactos,
            indice: 0,
            nombres: "Ana",
            apellidos: "Perez",
            nombreFormateado: "Ana Perez");
        ContactPhoneInfobip telefono = CrearTelefono(contacto, 0, "573100000000", "movil");
        telefono.WaId = "573100000000";
        contacto.ContactPhonesInfobip.Add(telefono);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTODatoContactoMensaje dato = Assert.Single(
            resultado.Solicitud!.Mensaje.Contactos[0].Datos);
        Assert.Equal("573100000000", dato.IdentificadorWhatsApp);
        Assert.Equal("573100000000", dato.Valor);
    }

    [Fact]
    public void ConversionReaccion_Emoji_DebeReferirMensaje()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("REACTION");
        mensajeDe(recepcion).ReactionMessageInfobip = new ReactionMessageInfobip
        {
            Emoji = "\U0001F44D",
            Action = "ADDED",
            RecordCreatedAt = FechaRecepcion,
            InboundMessageInfobip = mensajeDe(recepcion)
        };
        mensajeDe(recepcion).MessageContextInfobip = new MessageContextInfobip
        {
            Id = "wamid.reaccionado",
            RecordCreatedAt = FechaRecepcion,
            InboundMessageInfobip = mensajeDe(recepcion)
        };

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("reaccion", mensaje.TipoMensaje);
        Assert.Equal("\U0001F44D", mensaje.Contenido);
        Assert.Equal("wamid.reaccionado", mensaje.IdentificadorExternoMensajeReferido);
    }

    [Theory]
    [InlineData(null, "ADDED")]
    [InlineData("", "ADDED")]
    [InlineData("\U0001F44D", "REMOVED")]
    public void ConversionReaccion_Retirada_DebeTenerContenidoNulo(
        string? emoji,
        string accion)
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("REACTION");
        mensajeDe(recepcion).ReactionMessageInfobip = new ReactionMessageInfobip
        {
            Emoji = emoji,
            Action = accion,
            RecordCreatedAt = FechaRecepcion,
            InboundMessageInfobip = mensajeDe(recepcion)
        };

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        Assert.Equal("reaccion", resultado.Solicitud!.Mensaje.TipoMensaje);
        Assert.Null(resultado.Solicitud.Mensaje.Contenido);
    }

    [Theory]
    [InlineData("INTERACTIVE_BUTTON_REPLY", "boton-1", "Si", null)]
    [InlineData("INTERACTIVE_LIST_REPLY", "lista-1", "Opcion uno", "Descripcion uno")]
    [InlineData("BUTTON", "payload-1", "Si", null)]
    public void ConversionRespuestaInteractiva(
        string tipo,
        string identificador,
        string titulo,
        string? descripcion)
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(tipo, identificador, titulo, descripcion);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("respuesta_interactiva", mensaje.TipoMensaje);
        Assert.Equal(titulo, mensaje.Contenido);
        DTORespuestaInteractivaMensaje respuesta = Assert.IsType<DTORespuestaInteractivaMensaje>(
            mensaje.RespuestaInteractiva);
        Assert.Equal(identificador, respuesta.IdentificadorOpcion);
        Assert.Equal(titulo, respuesta.TituloOpcion);
        Assert.Equal(descripcion, respuesta.DescripcionOpcion);
    }

    [Fact]
    public void ConversionFormulario_Arbol_DebeAplanarseEnRutas()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("INTERACTIVE_FLOW_REPLY");
        FlowReplyMessageInfobip flow = new()
        {
            Text = "Formulario enviado",
            RecordCreatedAt = FechaRecepcion,
            InboundMessageInfobip = mensajeDe(recepcion)
        };

        FlowResponseNodeInfobip direccion = CrearNodoObjeto(flow, "direccion");
        direccion.Children.Add(CrearNodoTexto(flow, direccion, "ciudad", "Bogota"));
        direccion.Children.Add(CrearNodoTexto(flow, direccion, "pais", "Colombia"));
        flow.FlowResponseNodesInfobip.Add(direccion);

        FlowResponseNodeInfobip productos = CrearNodoArreglo(flow, "productos");
        FlowResponseNodeInfobip producto0 = CrearNodoObjeto(flow, null, 0, productos);
        producto0.Children.Add(CrearNodoTexto(flow, producto0, "sku", "A-1"));
        producto0.Children.Add(CrearNodoNumero(flow, producto0, "cantidad", 2.5m));
        FlowResponseNodeInfobip producto1 = CrearNodoObjeto(flow, null, 1, productos);
        producto1.Children.Add(CrearNodoTexto(flow, producto1, "sku", "B-2"));
        productos.Children.Add(producto0);
        productos.Children.Add(producto1);
        flow.FlowResponseNodesInfobip.Add(productos);

        FlowResponseNodeInfobip activo = CrearNodoBooleano(flow, "activo", true);
        FlowResponseNodeInfobip nota = CrearNodoNulo(flow, "nota");

        flow.FlowResponseNodesInfobip.Add(activo);
        flow.FlowResponseNodesInfobip.Add(nota);
        mensajeDe(recepcion).FlowReplyMessageInfobip = flow;

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("formulario", mensaje.TipoMensaje);
        Assert.Equal("Formulario enviado", mensaje.Contenido);
        Assert.Equal(
            [
                "direccion.ciudad",
                "direccion.pais",
                "productos[0].sku",
                "productos[0].cantidad",
                "productos[1].sku",
                "activo",
                "nota"
            ],
            mensaje.CamposFormulario.Select(campo => campo.Ruta));
        Assert.Equal(
            ["Bogota", "Colombia", "A-1", "2.5", "B-2", "true", null],
            mensaje.CamposFormulario.Select(campo => campo.Valor));
        Assert.Equal(
            [1, 2, 3, 4, 5, 6, 7],
            mensaje.CamposFormulario.Select(campo => campo.Orden));
    }

    [Fact]
    public void ConversionSticker_DebeSerArchivoWebp()
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion("STICKER");

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        DTOMensajeEntrante mensaje = resultado.Solicitud!.Mensaje;
        Assert.Equal("sticker", mensaje.TipoMensaje);
        DTOArchivoMensaje archivo = Assert.Single(mensaje.Archivos);
        Assert.Equal("image/webp", archivo.TipoContenido);
        Assert.Equal(UrlSticker, archivo.UbicacionArchivo);
        Assert.Equal("sticker.webp", archivo.NombreArchivo);
        Assert.Equal("infobip", archivo.ProveedorAlmacenamiento);
        Assert.Equal(recepcion.MessageId, archivo.IdentificadorExternoArchivo);
    }

    [Theory]
    [InlineData("CONTACT")]
    [InlineData("REACTION")]
    [InlineData("INTERACTIVE_BUTTON_REPLY")]
    [InlineData("INTERACTIVE_LIST_REPLY")]
    [InlineData("BUTTON")]
    [InlineData("INTERACTIVE_FLOW_REPLY")]
    [InlineData("STICKER")]
    public void Convertidor_TiposNuevos_NoDebenSerNoSoportados(string tipo)
    {
        WebhookReceiptInfobip recepcion = CrearRecepcion(tipo);

        ResultadoConversionMensajeEntranteInfobip resultado =
            CrearConvertidor().Convertir(recepcion);

        Assert.True(resultado.Convertido, resultado.Error);
        Assert.NotEqual("no_soportado", resultado.Solicitud!.Mensaje.TipoMensaje);
    }

    private static ConvertidorMensajeEntranteInfobipServicio CrearConvertidor()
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
            new ConversionNoSoportadoInfobip()
        ]);
    }

    private static InboundMessageInfobip mensajeDe(WebhookReceiptInfobip recepcion)
    {
        return recepcion.InboundMessageInfobip;
    }

    private static WebhookReceiptInfobip CrearRecepcion(string tipo)
    {
        return CrearRecepcion(tipo, "seleccion-1", "Titulo", null);
    }

    private static WebhookReceiptInfobip CrearRecepcion(
        string tipo,
        string identificador,
        string titulo,
        string? descripcion)
    {
        WebhookReceiptInfobip recepcion = new()
        {
            RecordId = 91,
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
                        Id = identificador,
                        Title = titulo,
                        RecordCreatedAt = FechaRecepcion,
                        InboundMessageInfobip = mensaje
                    };
                break;
            case "INTERACTIVE_LIST_REPLY":
                mensaje.InteractiveListReplyMessageInfobip =
                    new InteractiveListReplyMessageInfobip
                    {
                        Id = identificador,
                        Title = titulo,
                        Description = descripcion,
                        RecordCreatedAt = FechaRecepcion,
                        InboundMessageInfobip = mensaje
                    };
                break;
            case "BUTTON":
                mensaje.ButtonMessageInfobip = new ButtonMessageInfobip
                {
                    Text = titulo,
                    Payload = identificador,
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "INTERACTIVE_FLOW_REPLY":
                mensaje.FlowReplyMessageInfobip = new FlowReplyMessageInfobip
                {
                    Text = "Formulario enviado",
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
            case "STICKER":
                mensaje.StickerMessageInfobip = new StickerMessageInfobip
                {
                    Url = UrlSticker,
                    RecordCreatedAt = FechaRecepcion,
                    InboundMessageInfobip = mensaje
                };
                break;
        }

        return recepcion;
    }

    private static SharedContactInfobip CrearContacto(
        ContactMessageInfobip propietario,
        int indice,
        string nombres,
        string apellidos,
        string nombreFormateado)
    {
        SharedContactInfobip contacto = new()
        {
            ContactIndex = indice,
            FirstName = nombres,
            LastName = apellidos,
            FormattedName = nombreFormateado,
            RecordCreatedAt = FechaRecepcion,
            ContactMessageInfobip = propietario
        };
        propietario.SharedContactsInfobip.Add(contacto);
        return contacto;
    }

    private static ContactPhoneInfobip CrearTelefono(
        SharedContactInfobip propietario,
        int indice,
        string valor,
        string tipo)
    {
        return new ContactPhoneInfobip
        {
            PhoneIndex = indice,
            Phone = valor,
            Type = tipo,
            RecordCreatedAt = FechaRecepcion,
            SharedContactInfobip = propietario
        };
    }

    private static ContactEmailInfobip CrearCorreo(
        SharedContactInfobip propietario,
        int indice,
        string valor)
    {
        return new ContactEmailInfobip
        {
            EmailIndex = indice,
            Email = valor,
            Type = "trabajo",
            RecordCreatedAt = FechaRecepcion,
            SharedContactInfobip = propietario
        };
    }

    private static FlowResponseNodeInfobip CrearNodoObjeto(
        FlowReplyMessageInfobip flow,
        string? clave,
        int? elemento = null,
        FlowResponseNodeInfobip? padre = null)
    {
        return CrearNodo(flow, padre, clave, elemento, "OBJECT");
    }

    private static FlowResponseNodeInfobip CrearNodoArreglo(
        FlowReplyMessageInfobip flow,
        string clave)
    {
        return CrearNodo(flow, null, clave, null, "ARRAY");
    }

    private static FlowResponseNodeInfobip CrearNodoTexto(
        FlowReplyMessageInfobip flow,
        FlowResponseNodeInfobip padre,
        string clave,
        string valor)
    {
        FlowResponseNodeInfobip nodo = CrearNodo(flow, padre, clave, null, "STRING");
        nodo.TextValue = valor;
        return nodo;
    }

    private static FlowResponseNodeInfobip CrearNodoNumero(
        FlowReplyMessageInfobip flow,
        FlowResponseNodeInfobip padre,
        string clave,
        decimal valor)
    {
        FlowResponseNodeInfobip nodo = CrearNodo(flow, padre, clave, null, "NUMBER");
        nodo.NumericValue = valor;
        return nodo;
    }

    private static FlowResponseNodeInfobip CrearNodoBooleano(
        FlowReplyMessageInfobip flow,
        string clave,
        bool valor)
    {
        FlowResponseNodeInfobip nodo = CrearNodo(flow, null, clave, null, "BOOLEAN");
        nodo.BooleanValue = valor;
        return nodo;
    }

    private static FlowResponseNodeInfobip CrearNodoNulo(
        FlowReplyMessageInfobip flow,
        string clave)
    {
        return CrearNodo(flow, null, clave, null, "NULL");
    }

    private static FlowResponseNodeInfobip CrearNodo(
        FlowReplyMessageInfobip flow,
        FlowResponseNodeInfobip? padre,
        string? clave,
        int? elemento,
        string tipoNodo)
    {
        return new FlowResponseNodeInfobip
        {
            Key = clave,
            ElementIndex = elemento,
            NodeType = tipoNodo,
            RecordCreatedAt = FechaRecepcion,
            FlowReplyMessageInfobip = flow,
            Parent = padre
        };
    }
}
