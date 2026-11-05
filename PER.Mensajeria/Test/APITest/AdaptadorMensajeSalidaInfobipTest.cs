using System.Text.Json;
using System.Text.Json.Nodes;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace APITest;

public class AdaptadorMensajeSalidaInfobipTest
{
    [Theory]
    [InlineData("texto", "/whatsapp/1/message/text")]
    [InlineData("imagen", "/whatsapp/1/message/image")]
    [InlineData("audio", "/whatsapp/1/message/audio")]
    [InlineData("video", "/whatsapp/1/message/video")]
    [InlineData("documento", "/whatsapp/1/message/document")]
    [InlineData("ubicacion", "/whatsapp/1/message/location")]
    public void Adaptar_TipoSoportado_DebeConstruirSolicitud(
        string tipoMensaje,
        string endpoint)
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje(tipoMensaje);

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.True(resultado.Exitosa, resultado.Error);
        Assert.NotNull(resultado.Solicitud);
        Assert.Equal(endpoint, resultado.Solicitud.Endpoint);
        using JsonDocument documento = JsonDocument.Parse(resultado.Solicitud.CuerpoJson);
        JsonElement raiz = documento.RootElement;
        Assert.Equal("573213155912", raiz.GetProperty("from").GetString());
        Assert.Equal("573163432479", raiz.GetProperty("to").GetString());
        Assert.Equal("41", raiz.GetProperty("callbackData").GetString());
        Assert.True(raiz.TryGetProperty("content", out JsonElement contenido));

        if (tipoMensaje == "texto")
        {
            Assert.Equal("Mensaje de prueba", contenido.GetProperty("text").GetString());
        }
        else if (tipoMensaje == "ubicacion")
        {
            Assert.Equal(4.710989, contenido.GetProperty("latitude").GetDouble(), 6);
            Assert.Equal(-74.07209, contenido.GetProperty("longitude").GetDouble(), 6);
        }
        else
        {
            Assert.Equal(
                "https://archivos.example.com/archivo.pdf",
                contenido.GetProperty("mediaUrl").GetString());
        }
    }

    [Fact]
    public void Adaptar_Plantilla_DebeUsarEndpointTemplate()
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("texto");
        mensaje.Plantilla = new DTOPlantillaMensajeSaliente
        {
            NombrePlantilla = "test_whatsapp_template_en",
            Idioma = "en",
            Marcadores = ["Mario"]
        };

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.True(resultado.Exitosa, resultado.Error);
        Assert.NotNull(resultado.Solicitud);
        Assert.Equal(
            "/whatsapp/1/message/template",
            resultado.Solicitud.Endpoint);

        const string esperado = """
            {
              "messages": [
                {
                  "from": "573213155912",
                  "to": "573163432479",
                  "callbackData": "41",
                  "content": {
                    "templateName": "test_whatsapp_template_en",
                    "templateData": {
                      "body": { "placeholders": ["Mario"] }
                    },
                    "language": "en"
                  }
                }
              ]
            }
            """;

        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse(esperado),
            JsonNode.Parse(resultado.Solicitud.CuerpoJson)));
    }

    [Fact]
    public void Adaptar_Botones()
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("botones");
        mensaje.Mensaje.Contenido = "Prueba 2: botones con pie largo";
        mensaje.Mensaje.Interactivo = new DTOMensajeInteractivoSaliente
        {
            Pie = "Pie de 45 caracteres para la prueba 2 de PER."
        };
        mensaje.Mensaje.Opciones.AddRange(
        [
            new DTOOpcionMensajeSaliente
            {
                Orden = 1,
                Identificador = "si",
                Titulo = "Sí"
            },
            new DTOOpcionMensajeSaliente
            {
                Orden = 2,
                Identificador = "no",
                Titulo = "No"
            }
        ]);

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.True(resultado.Exitosa, resultado.Error);
        Assert.NotNull(resultado.Solicitud);
        Assert.Equal(
            "/whatsapp/1/message/interactive/buttons",
            resultado.Solicitud.Endpoint);

        const string esperado = """
            {
              "from": "573213155912",
              "to": "573163432479",
              "callbackData": "41",
              "content": {
                "body": { "text": "Prueba 2: botones con pie largo" },
                "action": {
                  "buttons": [
                    { "type": "REPLY", "id": "si", "title": "Sí" },
                    { "type": "REPLY", "id": "no", "title": "No" }
                  ]
                },
                "footer": { "text": "Pie de 45 caracteres para la prueba 2 de PER." }
              }
            }
            """;

        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse(esperado),
            JsonNode.Parse(resultado.Solicitud.CuerpoJson)));

        using JsonDocument documento = JsonDocument.Parse(resultado.Solicitud.CuerpoJson);
        JsonElement botones = documento.RootElement
            .GetProperty("content")
            .GetProperty("action")
            .GetProperty("buttons");
        Assert.Equal(2, botones.GetArrayLength());
        Assert.Equal("REPLY", botones[0].GetProperty("type").GetString());
        Assert.Equal("si", botones[0].GetProperty("id").GetString());
        Assert.Equal("Sí", botones[0].GetProperty("title").GetString());
        Assert.Equal("no", botones[1].GetProperty("id").GetString());
        Assert.Equal("No", botones[1].GetProperty("title").GetString());
    }

    [Fact]
    public void Adaptar_EncabezadoYPie_DebeIncluirlosEnElJson()
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("botones");
        mensaje.Mensaje.Contenido = "Confirma el pedido";
        mensaje.Mensaje.Interactivo = new DTOMensajeInteractivoSaliente
        {
            Encabezado = "Pedido 42",
            Pie = "Gracias por tu compra"
        };
        mensaje.Mensaje.Opciones.Add(new DTOOpcionMensajeSaliente
        {
            Orden = 1,
            Identificador = "si",
            Titulo = "Sí"
        });

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.True(resultado.Exitosa, resultado.Error);
        using JsonDocument documento = JsonDocument.Parse(resultado.Solicitud!.CuerpoJson);
        JsonElement contenido = documento.RootElement.GetProperty("content");
        JsonElement encabezado = contenido.GetProperty("header");
        Assert.Equal("TEXT", encabezado.GetProperty("type").GetString());
        Assert.Equal("Pedido 42", encabezado.GetProperty("text").GetString());
        Assert.Equal(
            "Gracias por tu compra",
            contenido.GetProperty("footer").GetProperty("text").GetString());
    }

    [Fact]
    public void Adaptar_Lista_DebeAgruparSeccionesRespetandoOrden()
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("lista");
        mensaje.Mensaje.Contenido = "Elige una opción";
        mensaje.Mensaje.Interactivo = new DTOMensajeInteractivoSaliente
        {
            TextoBoton = "Ver opciones"
        };
        mensaje.Mensaje.Opciones.AddRange(
        [
            new DTOOpcionMensajeSaliente
            {
                Orden = 1,
                Seccion = "Bebidas",
                Identificador = "op-1",
                Titulo = "Café",
                Descripcion = "Caliente"
            },
            new DTOOpcionMensajeSaliente
            {
                Orden = 2,
                Seccion = "Comidas",
                Identificador = "op-2",
                Titulo = "Pan",
                Descripcion = "Recién horneado"
            },
            new DTOOpcionMensajeSaliente
            {
                Orden = 3,
                Seccion = "Bebidas",
                Identificador = "op-3",
                Titulo = "Té",
                Descripcion = "Con hielo"
            }
        ]);

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.True(resultado.Exitosa, resultado.Error);
        Assert.Equal("/whatsapp/1/message/interactive/list", resultado.Solicitud!.Endpoint);
        using JsonDocument documento = JsonDocument.Parse(resultado.Solicitud.CuerpoJson);
        JsonElement accion = documento.RootElement
            .GetProperty("content")
            .GetProperty("action");
        Assert.Equal("Ver opciones", accion.GetProperty("title").GetString());

        JsonElement secciones = accion.GetProperty("sections");
        Assert.Equal(2, secciones.GetArrayLength());

        JsonElement bebidas = secciones[0];
        Assert.Equal("Bebidas", bebidas.GetProperty("title").GetString());
        JsonElement filasBebidas = bebidas.GetProperty("rows");
        Assert.Equal(2, filasBebidas.GetArrayLength());
        Assert.Equal("op-1", filasBebidas[0].GetProperty("id").GetString());
        Assert.Equal("Café", filasBebidas[0].GetProperty("title").GetString());
        Assert.Equal("Caliente", filasBebidas[0].GetProperty("description").GetString());
        Assert.Equal("op-3", filasBebidas[1].GetProperty("id").GetString());

        JsonElement comidas = secciones[1];
        Assert.Equal("Comidas", comidas.GetProperty("title").GetString());
        JsonElement filasComidas = comidas.GetProperty("rows");
        Assert.Equal(1, filasComidas.GetArrayLength());
        Assert.Equal("op-2", filasComidas[0].GetProperty("id").GetString());
        Assert.Equal(
            "Recién horneado",
            filasComidas[0].GetProperty("description").GetString());
    }

    [Fact]
    public void Adaptar_ListaSinSeccion_DebeCrearUnaSolaSeccionSinTitulo()
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("lista");
        mensaje.Mensaje.Contenido = "Elige una opción";
        mensaje.Mensaje.Interactivo = new DTOMensajeInteractivoSaliente
        {
            TextoBoton = "Ver opciones"
        };
        mensaje.Mensaje.Opciones.AddRange(
        [
            new DTOOpcionMensajeSaliente
            {
                Orden = 1,
                Identificador = "op-1",
                Titulo = "Opción 1"
            },
            new DTOOpcionMensajeSaliente
            {
                Orden = 2,
                Identificador = "op-2",
                Titulo = "Opción 2"
            }
        ]);

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.True(resultado.Exitosa, resultado.Error);
        using JsonDocument documento = JsonDocument.Parse(resultado.Solicitud!.CuerpoJson);
        JsonElement secciones = documento.RootElement
            .GetProperty("content")
            .GetProperty("action")
            .GetProperty("sections");
        Assert.Equal(1, secciones.GetArrayLength());
        Assert.False(secciones[0].TryGetProperty("title", out _));
        Assert.Equal(2, secciones[0].GetProperty("rows").GetArrayLength());
    }

    [Fact]
    public void Adaptar_Contacto_DebeConstruirSolicitudDeContacto()
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("contacto");
        mensaje.Mensaje.Contactos.Add(new DTOContactoMensaje
        {
            Orden = 1,
            NombreFormateado = "Ana Pérez",
            Nombres = "Ana",
            Apellidos = "Pérez",
            Datos =
            [
                new DTODatoContactoMensaje
                {
                    Tipo = "telefono",
                    Orden = 1,
                    Etiqueta = "CELL",
                    Valor = "573001112233",
                    IdentificadorWhatsApp = "573001112233"
                },
                new DTODatoContactoMensaje
                {
                    Tipo = "email",
                    Orden = 2,
                    Etiqueta = "WORK",
                    Valor = "ana@example.com"
                },
                new DTODatoContactoMensaje
                {
                    Tipo = "url",
                    Orden = 3,
                    Etiqueta = "WORK",
                    Valor = "https://example.com/ana"
                }
            ]
        });

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.True(resultado.Exitosa, resultado.Error);
        Assert.Equal("/whatsapp/1/message/contact", resultado.Solicitud!.Endpoint);
        using JsonDocument documento = JsonDocument.Parse(resultado.Solicitud.CuerpoJson);
        JsonElement contacto = documento.RootElement
            .GetProperty("content")
            .GetProperty("contacts")[0];
        JsonElement nombre = contacto.GetProperty("name");
        Assert.Equal("Ana Pérez", nombre.GetProperty("formattedName").GetString());
        Assert.Equal("Ana", nombre.GetProperty("firstName").GetString());
        Assert.Equal("Pérez", nombre.GetProperty("lastName").GetString());

        JsonElement telefono = contacto.GetProperty("phones")[0];
        Assert.Equal("573001112233", telefono.GetProperty("phone").GetString());
        Assert.Equal("CELL", telefono.GetProperty("type").GetString());
        Assert.Equal("573001112233", telefono.GetProperty("waId").GetString());

        JsonElement correo = contacto.GetProperty("emails")[0];
        Assert.Equal("ana@example.com", correo.GetProperty("email").GetString());
        Assert.Equal("WORK", correo.GetProperty("type").GetString());

        JsonElement url = contacto.GetProperty("urls")[0];
        Assert.Equal("https://example.com/ana", url.GetProperty("url").GetString());
        Assert.Equal("WORK", url.GetProperty("type").GetString());
    }

    [Fact]
    public void Adaptar_Contacto_DireccionYFecha()
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("contacto");
        mensaje.Mensaje.Contactos.Add(new DTOContactoMensaje
        {
            Orden = 1,
            NombreFormateado = "Ana Pérez",
            Nombres = "Ana",
            FechaNacimiento = new DateOnly(1990, 5, 17),
            Organizacion = "PER",
            Departamento = "Ventas",
            Cargo = "Gerente",
            Direcciones =
            [
                new DTODireccionContactoMensaje
                {
                    Orden = 1,
                    Etiqueta = "HOME",
                    Calle = "Calle 123 # 45-67",
                    Ciudad = "Bogotá",
                    DepartamentoEstado = "Cundinamarca",
                    CodigoPostal = "110111",
                    Pais = "Colombia",
                    CodigoPais = "CO"
                }
            ]
        });

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.True(resultado.Exitosa, resultado.Error);
        using JsonDocument documento = JsonDocument.Parse(resultado.Solicitud!.CuerpoJson);
        JsonElement contacto = documento.RootElement
            .GetProperty("content")
            .GetProperty("contacts")[0];

        JsonElement direccion = contacto.GetProperty("addresses")[0];
        Assert.Equal("Calle 123 # 45-67", direccion.GetProperty("street").GetString());
        Assert.Equal("Bogotá", direccion.GetProperty("city").GetString());
        Assert.Equal("Cundinamarca", direccion.GetProperty("state").GetString());
        Assert.Equal("110111", direccion.GetProperty("zip").GetString());
        Assert.Equal("Colombia", direccion.GetProperty("country").GetString());
        Assert.Equal("CO", direccion.GetProperty("countryCode").GetString());
        Assert.Equal("HOME", direccion.GetProperty("type").GetString());

        Assert.Equal("1990-05-17", contacto.GetProperty("birthday").GetString());

        JsonElement organizacion = contacto.GetProperty("org");
        Assert.Equal("PER", organizacion.GetProperty("company").GetString());
        Assert.Equal("Ventas", organizacion.GetProperty("department").GetString());
        Assert.Equal("Gerente", organizacion.GetProperty("title").GetString());
    }

    [Fact]
    public void Adaptar_BotonesSinOpciones_DebeFallar()
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("botones");
        mensaje.Mensaje.Contenido = "Confirma el pedido";

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.False(resultado.Exitosa);
        Assert.Null(resultado.Solicitud);
        Assert.Contains("opciones", resultado.Error);
    }

    [Fact]
    public void Adaptador_EstrategiaDuplicada_DebeLanzar()
    {
        InvalidOperationException excepcion = Assert.Throws<InvalidOperationException>(
            () => new AdaptadorMensajeSalidaInfobip(
            [
                new EstrategiaAdaptacionTextoInfobip(),
                new EstrategiaTextoDuplicadoPrueba()
            ]));

        Assert.Contains(nameof(EstrategiaAdaptacionTextoInfobip), excepcion.Message);
        Assert.Contains(nameof(EstrategiaTextoDuplicadoPrueba), excepcion.Message);
    }

    [Fact]
    public void Adaptar_MedioSinHttps_DebeFallarSinSolicitud()
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("imagen");
        mensaje.Mensaje.Archivos[0].UbicacionArchivo =
            "http://archivos.example.com/imagen.jpg";

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.False(resultado.Exitosa);
        Assert.Null(resultado.Solicitud);
        Assert.Contains("HTTPS", resultado.Error);
    }

    [Fact]
    public void Adaptar_DestinatarioNoTelefonico_DebeFallar()
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("texto");
        mensaje.TipoDestinatario = "usuario";

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.False(resultado.Exitosa);
        Assert.Contains("destinatario", resultado.Error);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"latitude\":4.710989}")]
    [InlineData("{\"longitude\":-74.07209}")]
    public void Adaptar_UbicacionSinCoordenadasCompletas_NoDebeCrearSolicitud(
        string contenido)
    {
        AdaptadorMensajeSalidaInfobip adaptador = CrearAdaptador();
        DTOEnvioMensajePendiente mensaje = CrearMensaje("ubicacion");
        mensaje.Mensaje.Contenido = contenido;

        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(mensaje);

        Assert.False(resultado.Exitosa);
        Assert.Null(resultado.Solicitud);
        Assert.Contains("coordenadas", resultado.Error, StringComparison.OrdinalIgnoreCase);
    }

    private static AdaptadorMensajeSalidaInfobip CrearAdaptador()
    {
        return new AdaptadorMensajeSalidaInfobip(
        [
            new EstrategiaAdaptacionTextoInfobip(),
            new EstrategiaAdaptacionMedioInfobip(),
            new EstrategiaAdaptacionUbicacionInfobip(),
            new EstrategiaAdaptacionBotonesInfobip(),
            new EstrategiaAdaptacionListaInfobip(),
            new EstrategiaAdaptacionContactoInfobip(),
            new EstrategiaAdaptacionPlantillaInfobip()
        ]);
    }

    private static DTOEnvioMensajePendiente CrearMensaje(string tipoMensaje)
    {
        DTOEnvioMensajePendiente mensaje = new()
        {
            IDEnvioMensaje = 41,
            Canal = "whatsapp",
            Cuenta = "573213155912",
            TipoDestinatario = "telefono",
            IdentificadorDestinatario = "573163432479",
            Mensaje = new DTOMensajeSaliente
            {
                TipoMensaje = tipoMensaje,
                Contenido = "Mensaje de prueba"
            }
        };

        if (tipoMensaje == "ubicacion")
        {
            mensaje.Mensaje.Contenido = """
                {
                  "Latitude": 4.710989,
                  "Longitude": -74.07209,
                  "Name": "Bogotá",
                  "Address": "Centro"
                }
                """;
        }
        else if (tipoMensaje is "imagen" or "audio" or "video" or "documento")
        {
            mensaje.Mensaje.Archivos.Add(new DTOArchivoMensaje
            {
                NombreArchivo = "archivo.pdf",
                TipoContenido = "application/pdf",
                UbicacionArchivo = "https://archivos.example.com/archivo.pdf"
            });
        }

        return mensaje;
    }

    private sealed class EstrategiaTextoDuplicadoPrueba :
        IEstrategiaAdaptacionSalidaInfobip
    {
        public IReadOnlyCollection<string> TiposMensaje { get; } = ["texto"];

        public DTOResultadoAdaptacionEnvioInfobip Adaptar(
            DTOEnvioMensajePendiente mensaje)
        {
            return new DTOResultadoAdaptacionEnvioInfobip();
        }
    }
}
