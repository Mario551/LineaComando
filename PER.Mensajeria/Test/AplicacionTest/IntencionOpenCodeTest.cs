using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AplicacionTest.Infraestructura;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;
using PER.Mensajeria.Entidad.DTO.IntencionOpenCode;

namespace AplicacionTest;

public class IntencionOpenCodeTest
{
    private const string PromptAgentePrueba =
        "Eres un agente de prueba especializado en pedidos.";

    [Fact]
    public void DTOOpenCodeRespuesta_DebeConservarCamposDesconocidos()
    {
        const string json = """
            {
              "info": {
                "id": "msg-1",
                "sessionID": "sesion-1",
                "role": "assistant",
                "providerID": "openrouter",
                "modelID": "minimax/minimax-m3",
                "tokens": {
                  "input": 1,
                  "output": 2,
                  "reasoning": 3,
                  "campo_tokens_nuevo": 4
                },
                "campo_info_nuevo": true
              },
              "parts": [
                {
                  "id": "parte-1",
                  "type": "text",
                  "text": "{\"accion\":\"no_responder\"}",
                  "campo_parte_nuevo": { "valor": 7 }
                }
              ],
              "campo_raiz_nuevo": "conservado"
            }
            """;

        DTOOpenCodeRespuestaMensaje? respuesta =
            JsonSerializer.Deserialize<DTOOpenCodeRespuestaMensaje>(json);

        Assert.NotNull(respuesta);
        Assert.True(
            respuesta.DatosAdicionales?.ContainsKey(
                "campo_raiz_nuevo"));
        Assert.True(
            respuesta.Informacion.DatosAdicionales?.ContainsKey(
                "campo_info_nuevo"));
        Assert.True(
            respuesta.Informacion.Tokens?.DatosAdicionales?.ContainsKey(
                "campo_tokens_nuevo"));
        Assert.True(
            Assert.Single(respuesta.Partes)
                .DatosAdicionales?.ContainsKey(
                    "campo_parte_nuevo"));
    }

    [Fact]
    public void CrearSolicitudDecision_DebeEnviarAgenteContextoOrdenadoYSinModelo()
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();
        SolicitudIntencionContexto solicitud =
            CrearSolicitudIntencion();
        solicitud.DatosIntermedios =
        [
            new DatoIntermedioContexto
            {
                Tipo = "dato_no_duplicable",
                Contenido = "NO_DUPLICAR_ESTE_DATO"
            }
        ];
        solicitud.MetadataEntradasContextoIA =
        [
            CrearEntrada(
                2,
                "tool",
                "resultado_comando",
                "Pedido 54013: despachado"),
            CrearEntrada(
                1,
                "user",
                "mensaje_entrada",
                "Consulta el pedido 54013")
        ];

        DTOOpenCodeMensajeSolicitud resultado =
            adaptador.CrearSolicitudDecision(solicitud);
        string solicitudJson = JsonSerializer.Serialize(resultado);

        Assert.Equal("mensajeria-contexto", resultado.Agente);
        Assert.Contains(
            PromptAgentePrueba,
            resultado.Sistema);
        Assert.Contains(
            "PROTOCOLO_TECNICO_OBLIGATORIO",
            resultado.Sistema);
        Assert.All(
            resultado.Herramientas,
            herramienta => Assert.False(herramienta.Value));
        Assert.Single(resultado.Partes);
        Assert.DoesNotContain(
            "NO_DUPLICAR_ESTE_DATO",
            resultado.Partes[0].Texto);
        Assert.DoesNotContain("\"model\"", solicitudJson);
        Assert.DoesNotContain("\"directory\"", solicitudJson);
        Assert.DoesNotContain("\"providerID\"", solicitudJson);

        using JsonDocument documento =
            JsonDocument.Parse(resultado.Partes[0].Texto);
        List<JsonElement> entradas = documento.RootElement
            .GetProperty("metadataEntradasContextoIA")
            .EnumerateArray()
            .ToList();
        Assert.Equal(2, entradas.Count);
        Assert.Equal(1, entradas[0].GetProperty("Orden").GetInt32());
        Assert.Equal(2, entradas[1].GetProperty("Orden").GetInt32());
        Assert.Equal(
            "2026-07-15T10:01:00",
            entradas[0].GetProperty("FechaEntrada").GetString());
    }

    [Fact]
    public void InterpretarDecision_DebeMapearComandoYMetadataTecnica()
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();
        ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> respuesta =
            CrearRespuestaExitosa(
                """
                {
                  "accion": "comando",
                  "codigoComando": "pedido consultar",
                  "parametros": { "pedido": "54013" }
                }
                """,
                "msg-assistant-1");

        ResultadoIntencionContexto resultado =
            adaptador.InterpretarDecision(
                CrearSolicitudIntencion(),
                respuesta);

        Assert.Equal(
            AccionContextoTipo.Comando,
            resultado.TipoAccion);
        Assert.Equal(
            "pedido consultar",
            resultado.CodigoComando);
        Assert.Equal(
            "54013",
            resultado.ParametrosComando["pedido"]);
        Assert.Equal(
            "msg-assistant-1",
            resultado.ToolCallID);
        Assert.Equal(
            "openrouter",
            resultado.InformacionTecnicaLlamadaIA.Proveedor);
        Assert.Equal(
            "minimax/minimax-m3",
            resultado.InformacionTecnicaLlamadaIA.Modelo);
        Assert.Equal(
            "razonamiento uno\nrazonamiento dos",
            resultado.InformacionTecnicaLlamadaIA.Reasoning);
        Assert.Equal(
            7,
            resultado.InformacionTecnicaLlamadaIA.ReasoningTokens);
        Assert.Equal(
            4,
            resultado.InformacionTecnicaLlamadaIA.CachedTokens);
        Assert.Equal(
            37,
            resultado.InformacionTecnicaLlamadaIA.TotalTokens);
        Assert.Contains(
            "razonamiento uno",
            resultado.InformacionTecnicaLlamadaIA
                .ReasoningDetailsJson);
    }

    [Fact]
    public void CrearSolicitudDecision_Data_DebePublicarseEnCatalogoAutorizado()
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();
        SolicitudIntencionContexto solicitud = CrearSolicitudIntencionConParametros(
            "modo",
            "data");

        DTOOpenCodeMensajeSolicitud resultado = adaptador.CrearSolicitudDecision(solicitud);

        using JsonDocument documento = JsonDocument.Parse(Assert.Single(resultado.Partes).Texto);
        JsonElement comando = Assert.Single(
            documento.RootElement.GetProperty("comandosAutorizados").EnumerateArray());
        JsonElement parametros = comando.GetProperty("Parametros");
        Assert.True(parametros.TryGetProperty("modo", out _));
        Assert.True(parametros.TryGetProperty("data", out _));
    }

    [Theory]
    [InlineData("{\"id\":1}", JsonValueKind.Object)]
    [InlineData("[1,2,3]", JsonValueKind.Array)]
    [InlineData("\"texto\"", JsonValueKind.String)]
    [InlineData("42", JsonValueKind.Number)]
    [InlineData("12.5", JsonValueKind.Number)]
    [InlineData("true", JsonValueKind.True)]
    [InlineData("false", JsonValueKind.False)]
    [InlineData("null", JsonValueKind.Null)]
    [InlineData("{ \"texto\": \"O'Connor --modo\", \"ruta\": \"C:\\\\tmp\", \"unicode\": \"\\u0041\" }", JsonValueKind.Object)]
    public void InterpretarDecision_Data_DebeConservarTextoYTipoJson(
        string dataJson,
        JsonValueKind tipoEsperado)
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();
        SolicitudIntencionContexto solicitud = CrearSolicitudIntencionConParametros(
            "modo",
            "data");
        string contenido = "{\"accion\":\"comando\","
            + "\"codigoComando\":\"pedido consultar\","
            + "\"parametros\":{\"modo\":\"validar\",\"data\":"
            + dataJson
            + "}}";

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            solicitud,
            CrearRespuestaExitosa(contenido));

        Assert.Equal(AccionContextoTipo.Comando, resultado.TipoAccion);
        Assert.Equal("validar", resultado.ParametrosComando["modo"]);
        Assert.Equal(dataJson, resultado.ParametrosComando["data"]);
        using JsonDocument documento = JsonDocument.Parse(resultado.ContenidoDecision);
        JsonElement data = documento.RootElement.GetProperty("parametros").GetProperty("data");
        using JsonDocument dataEsperada = JsonDocument.Parse(dataJson);
        Assert.Equal(tipoEsperado, data.ValueKind);
        Assert.True(JsonElement.DeepEquals(dataEsperada.RootElement, data));
    }

    [Theory]
    [InlineData("{\"pedido\":\"54013\",\"data\":{\"id\":1}}")]
    [InlineData("{\"pedido\":\"54013\",\"extra\":\"valor\"}")]
    public void InterpretarDecision_ParametroNoDeclarado_DebeRetornarError(
        string parametros)
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            CrearSolicitudIntencion(),
            CrearRespuestaExitosa(
                "{\"accion\":\"comando\",\"codigoComando\":\"pedido consultar\","
                + $"\"parametros\":{parametros}}}"));

        Assert.Equal(AccionContextoTipo.Error, resultado.TipoAccion);
        Assert.Contains("no declarados", resultado.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("{\"pedido\":\"54013\",\"pedido\":\"54014\"}", false)]
    [InlineData("{\"data\":{\"id\":1},\"data\":{\"id\":2}}", true)]
    public void InterpretarDecision_ParametroDuplicado_DebeRetornarError(
        string parametros,
        bool declaraData)
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();
        SolicitudIntencionContexto solicitud = declaraData
            ? CrearSolicitudIntencionConParametros("data")
            : CrearSolicitudIntencion();

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            solicitud,
            CrearRespuestaExitosa(
                "{\"accion\":\"comando\",\"codigoComando\":\"pedido consultar\","
                + $"\"parametros\":{parametros}}}"));

        Assert.Equal(AccionContextoTipo.Error, resultado.TipoAccion);
        Assert.Contains("mas de una vez", resultado.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InterpretarDecision_DebeMapearConsultaAnterior()
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado =
            adaptador.InterpretarDecision(
                CrearSolicitudIntencion(),
                CrearRespuestaExitosa(
                    """
                    {
                      "accion": "consultar_mensajes_linea_anterior",
                      "ciclosHaciaAtras": 2
                    }
                    """,
                    "msg-consulta-1"));

        Assert.Equal(
            AccionContextoTipo.ConsultarMensajesLineaAnterior,
            resultado.TipoAccion);
        Assert.Equal(2, resultado.CiclosHaciaAtras);
        Assert.Equal("msg-consulta-1", resultado.ToolCallID);
    }

    [Theory]
    [InlineData(
        "{\"accion\":\"responder\",\"mensajes\":[{\"tipoMensaje\":\"texto\",\"contenido\":\"Pedido listo\"}]}",
        AccionContextoTipo.Responder)]
    [InlineData(
        "{\"accion\":\"no_responder\",\"motivo\":\"No requiere respuesta\"}",
        AccionContextoTipo.NoResponder)]
    public void InterpretarDecision_DebeMapearResultadosTerminales(
        string contenido,
        AccionContextoTipo accionEsperada)
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado =
            adaptador.InterpretarDecision(
                CrearSolicitudIntencion(),
                CrearRespuestaExitosa(contenido));

        Assert.Equal(accionEsperada, resultado.TipoAccion);
        if (accionEsperada == AccionContextoTipo.Responder)
        {
            Assert.Equal(
                "Pedido listo",
                Assert.Single(resultado.MensajesSalientes).Contenido);
        }
    }

    [Fact]
    public void AdaptadorOpenCode_RespuestaConErroresDeValidacion_DebeSerSalidaInvalida()
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado =
            adaptador.InterpretarDecision(
                CrearSolicitudIntencion(),
                CrearRespuestaExitosa(CrearRespuestaCuatroBotones()));

        Assert.Equal(
            AccionContextoTipo.SalidaInvalida,
            resultado.TipoAccion);
        Assert.Contains(
            "Se requieren entre 1 y 3 botones",
            resultado.Error,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            resultado.ErroresValidacionSalida,
            error => error.Contains(
                "Se requieren entre 1 y 3 botones",
                StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(
        "{\"accion\":\"comando\",\"codigoComando\":\"inexistente\",\"parametros\":{}}",
        "desconocido")]
    [InlineData(
        "{\"accion\":\"comando\",\"codigoComando\":\"pedido consultar\",\"parametros\":{}}",
        "parametros obligatorios")]
    [InlineData(
        "{\"accion\":\"consultar_mensajes_linea_anterior\",\"ciclosHaciaAtras\":0}",
        "entera positiva")]
    [InlineData("no-es-json", "JSON")]
    public void InterpretarDecision_ContenidoInvalido_DebeRetornarError(
        string contenido,
        string textoEsperado)
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado =
            adaptador.InterpretarDecision(
                CrearSolicitudIntencion(),
                CrearRespuestaExitosa(contenido));

        Assert.Equal(
            AccionContextoTipo.Error,
            resultado.TipoAccion);
        Assert.Contains(
            textoEsperado,
            resultado.Error,
            StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AdaptadorOpenCode_RespuestaVacia_DebeSerSalidaInvalida(
        string? contenido)
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado =
            adaptador.InterpretarDecision(
                CrearSolicitudIntencion(),
                CrearRespuestaExitosa(contenido));

        Assert.Equal(
            AccionContextoTipo.SalidaInvalida,
            resultado.TipoAccion);
        Assert.Contains(
            "La respuesta llegó vacía",
            resultado.Error,
            StringComparison.Ordinal);
        Assert.Contains(
            resultado.ErroresValidacionSalida,
            error => error.Contains(
                "La respuesta llegó vacía",
                StringComparison.Ordinal));
        Assert.False(string.IsNullOrWhiteSpace(resultado.ContenidoDecision));
    }

    [Fact]
    public void AdaptadorOpenCode_ContenidoVacioTrasLimpiarJson_DebeSerSalidaInvalida()
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado =
            adaptador.InterpretarDecision(
                CrearSolicitudIntencion(),
                CrearRespuestaExitosa("```\n```"));

        Assert.Equal(
            AccionContextoTipo.SalidaInvalida,
            resultado.TipoAccion);
        Assert.Contains(
            "La respuesta llegó vacía",
            resultado.Error,
            StringComparison.Ordinal);
    }

    [Fact]
    public void InterpretarDecision_ErrorVentana_DebeRetornarLimiteReal()
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();
        DTOOpenCodeError errorOpenCode = new()
        {
            Nombre = "ProviderError",
            Datos = JsonSerializer.SerializeToElement(new
            {
                code = "context_length_exceeded",
                message = "context too long"
            })
        };
        ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> respuesta =
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Fallo(
                HttpStatusCode.BadRequest,
                "{}",
                """
                {
                  "name": "ProviderError",
                  "data": {
                    "code": "context_length_exceeded",
                    "message": "context too long"
                  }
                }
                """,
                "context too long",
                "ProviderError",
                errorOpenCode);

        ResultadoIntencionContexto resultado =
            adaptador.InterpretarDecision(
                CrearSolicitudIntencion(),
                respuesta);

        Assert.Equal(
            AccionContextoTipo.LimiteVentanaAlcanzado,
            resultado.TipoAccion);
        Assert.Equal(
            DeteccionLimiteVentanaContextoTipo.RechazoProveedor,
            resultado.DeteccionLimiteVentana);
    }

    [Fact]
    public void InterpretarDecision_SalidaTruncada_DebeRetornarError()
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();
        ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> respuesta =
            CrearRespuestaExitosa(
                "{\"accion\":\"no_responder\"}");
        respuesta.Respuesta!.Informacion.RazonFinalizacion = "length";

        ResultadoIntencionContexto resultado =
            adaptador.InterpretarDecision(
                CrearSolicitudIntencion(),
                respuesta);

        Assert.Equal(
            AccionContextoTipo.Error,
            resultado.TipoAccion);
        Assert.Contains(
            "tokens de salida",
            resultado.Error,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OpenCodeCliente_DebeUsarRutasYContratoSinExponerCredenciales()
    {
        ManejadorHttpSecuenciaPrueba manejador = new();
        manejador.AgregarRespuesta(
            HttpStatusCode.OK,
            """
            {
              "id": "sesion-1",
              "title": "prueba"
            }
            """);
        manejador.AgregarRespuesta(
            HttpStatusCode.OK,
            CrearRespuestaMensajeJson(
                "{\"accion\":\"no_responder\"}"));
        manejador.AgregarRespuesta(
            HttpStatusCode.OK,
            "true");
        manejador.AgregarRespuesta(
            HttpStatusCode.OK,
            "true");
        using HttpClient httpClient = new(manejador)
        {
            BaseAddress = new Uri("http://opencode:4096/")
        };
        httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(
                    Encoding.UTF8.GetBytes(
                        "opencode:clave-secreta")));
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeCliente cliente = new(
            httpClient,
            new LoggerPrueba<OpenCodeCliente>(registroLogger));

        ResultadoOpenCodeCliente<DTOOpenCodeSesion> sesion =
            await cliente.CrearSesionAsync(
                new DTOOpenCodeCrearSesionSolicitud
                {
                    Titulo = "prueba"
                },
                CancellationToken.None);
        DTOOpenCodeMensajeSolicitud solicitudMensaje =
            CrearAdaptador().CrearSolicitudDecision(
                CrearSolicitudIntencion());
        ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> mensaje =
            await cliente.EnviarMensajeAsync(
                "sesion-1",
                solicitudMensaje,
                CancellationToken.None);
        ResultadoOpenCodeCliente<bool> cancelacion =
            await cliente.AbortarSesionAsync(
                "sesion-1",
                CancellationToken.None);
        ResultadoOpenCodeCliente<bool> eliminacion =
            await cliente.EliminarSesionAsync(
                "sesion-1",
                CancellationToken.None);

        Assert.True(sesion.Exitoso);
        Assert.True(mensaje.Exitoso);
        Assert.True(cancelacion.Exitoso);
        Assert.True(eliminacion.Exitoso);
        Assert.Equal(
            [
                HttpMethod.Post,
                HttpMethod.Post,
                HttpMethod.Post,
                HttpMethod.Delete
            ],
            manejador.Peticiones.Select(peticion => peticion.Metodo));
        Assert.Equal(
            "http://opencode:4096/session",
            manejador.Peticiones[0].Uri.ToString());
        Assert.Equal(
            "http://opencode:4096/session/sesion-1/message",
            manejador.Peticiones[1].Uri.ToString());
        Assert.Equal(
            "http://opencode:4096/session/sesion-1/abort",
            manejador.Peticiones[2].Uri.ToString());
        Assert.Equal(
            "http://opencode:4096/session/sesion-1",
            manejador.Peticiones[3].Uri.ToString());
        Assert.All(
            manejador.Peticiones,
            peticion => Assert.Equal(
                "Basic",
                peticion.Autorizacion?.Scheme));
        Assert.DoesNotContain(
            "clave-secreta",
            mensaje.SolicitudJson);
        Assert.DoesNotContain(
            "\"model\"",
            mensaje.SolicitudJson);
        Assert.DoesNotContain(
            "\"directory\"",
            mensaje.SolicitudJson);
        Assert.DoesNotContain(
            registroLogger.Entradas,
            entrada => entrada.Mensaje.Contains(
                "clave-secreta",
                StringComparison.Ordinal));
        registroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task OpenCodeCliente_JsonInvalido_DebePreservarStatusYCuerpo()
    {
        ManejadorHttpSecuenciaPrueba manejador = new();
        manejador.AgregarRespuesta(
            HttpStatusCode.OK,
            "respuesta-no-json");
        using HttpClient httpClient = new(manejador)
        {
            BaseAddress = new Uri("http://opencode:4096/")
        };
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeCliente cliente = new(
            httpClient,
            new LoggerPrueba<OpenCodeCliente>(registroLogger));

        ResultadoOpenCodeCliente<DTOOpenCodeSesion> resultado =
            await cliente.CrearSesionAsync(
                new DTOOpenCodeCrearSesionSolicitud
                {
                    Titulo = "prueba"
                },
                CancellationToken.None);

        Assert.False(resultado.Exitoso);
        Assert.Equal(HttpStatusCode.OK, resultado.CodigoEstado);
        Assert.Equal(
            "respuesta-no-json",
            resultado.RespuestaJson);
        Assert.Equal("invalid_json", resultado.TipoError);
        registroLogger.AssertContieneError("JSON invalido");
    }

    [Fact]
    public async Task OpenCodeCliente_AgenteInexistente_DebePreservarErrorHttp()
    {
        const string cuerpo = """
            {
              "name": "AgentNotFoundError",
              "data": {
                "message": "Agent mensajeria-contexto not found"
              }
            }
            """;
        ManejadorHttpSecuenciaPrueba manejador = new();
        manejador.AgregarRespuesta(
            HttpStatusCode.NotFound,
            cuerpo);
        using HttpClient httpClient = new(manejador)
        {
            BaseAddress = new Uri("http://opencode:4096/")
        };
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeCliente cliente = new(
            httpClient,
            new LoggerPrueba<OpenCodeCliente>(registroLogger));

        ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> resultado =
            await cliente.EnviarMensajeAsync(
                "sesion-1",
                CrearAdaptador().CrearSolicitudDecision(
                    CrearSolicitudIntencion()),
                CancellationToken.None);

        Assert.False(resultado.Exitoso);
        Assert.Equal(HttpStatusCode.NotFound, resultado.CodigoEstado);
        Assert.Equal(cuerpo, resultado.RespuestaJson);
        Assert.Equal("AgentNotFoundError", resultado.TipoError);
        Assert.Contains("not found", resultado.Error);
        registroLogger.AssertContieneError("AgentNotFoundError");
    }

    [Fact]
    public async Task OpenCodeCliente_TimeoutInterno_DebeRetornarErrorTecnico()
    {
        using HttpClient httpClient =
            new(new ManejadorHttpEsperaPrueba())
            {
                BaseAddress = new Uri("http://opencode:4096/"),
                Timeout = TimeSpan.FromMilliseconds(50)
            };
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeCliente cliente = new(
            httpClient,
            new LoggerPrueba<OpenCodeCliente>(registroLogger));

        ResultadoOpenCodeCliente<DTOOpenCodeSesion> resultado =
            await cliente.CrearSesionAsync(
                new DTOOpenCodeCrearSesionSolicitud
                {
                    Titulo = "prueba"
                },
                CancellationToken.None);

        Assert.False(resultado.Exitoso);
        Assert.Equal("timeout", resultado.TipoError);
        registroLogger.AssertContieneError("timeout");
    }

    [Fact]
    public async Task OpenCodeCliente_CancelacionExterna_DebePropagarse()
    {
        using HttpClient httpClient =
            new(new ManejadorHttpEsperaPrueba())
            {
                BaseAddress = new Uri("http://opencode:4096/"),
                Timeout = TimeSpan.FromMinutes(1)
            };
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeCliente cliente = new(
            httpClient,
            new LoggerPrueba<OpenCodeCliente>(registroLogger));
        using CancellationTokenSource cancelacion =
            new(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            cliente.CrearSesionAsync(
                new DTOOpenCodeCrearSesionSolicitud
                {
                    Titulo = "prueba"
                },
                cancelacion.Token));

        registroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task Intencion_DebeCrearEnviarYEliminarSesion()
    {
        ClienteOpenCodeSecuenciaPrueba cliente = new();
        cliente.AgregarRespuesta(
            CrearRespuestaExitosa(
                "{\"accion\":\"no_responder\",\"motivo\":\"prueba\"}"));
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeIntencionContextoServicio servicio = new(
            cliente,
            CrearAdaptador(),
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(
                registroLogger));

        ResultadoIntencionContexto resultado =
            await servicio.DecidirAsync(
                CrearSolicitudIntencion(),
                CancellationToken.None);

        Assert.Equal(
            AccionContextoTipo.NoResponder,
            resultado.TipoAccion);
        Assert.Equal(1, cliente.SesionesCreadas);
        Assert.Equal(1, cliente.MensajesEnviados);
        Assert.Equal(0, cliente.SesionesAbortadas);
        Assert.Equal(1, cliente.SesionesEliminadas);
        registroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task Intencion_FalloMensaje_DebeAbortarYEliminarSesion()
    {
        ClienteOpenCodeSecuenciaPrueba cliente = new();
        cliente.AgregarRespuesta(
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Fallo(
                HttpStatusCode.InternalServerError,
                "{}",
                "{\"error\":\"fallo\"}",
                "fallo OpenCode",
                "server_error"));
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeIntencionContextoServicio servicio = new(
            cliente,
            CrearAdaptador(),
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(
                registroLogger));

        ResultadoIntencionContexto resultado =
            await servicio.DecidirAsync(
                CrearSolicitudIntencion(),
                CancellationToken.None);

        Assert.Equal(
            AccionContextoTipo.Error,
            resultado.TipoAccion);
        Assert.Equal(1, cliente.SesionesAbortadas);
        Assert.Equal(1, cliente.SesionesEliminadas);
        registroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task Intencion_FalloAbortar_DebeIntentarEliminarSesion()
    {
        ClienteOpenCodeSecuenciaPrueba cliente = new()
        {
            FallarAbortar = true
        };
        cliente.AgregarRespuesta(
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Fallo(
                HttpStatusCode.InternalServerError,
                "{}",
                "{\"error\":\"fallo\"}",
                "fallo OpenCode",
                "server_error"));
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeIntencionContextoServicio servicio = new(
            cliente,
            CrearAdaptador(),
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(
                registroLogger));

        ResultadoIntencionContexto resultado =
            await servicio.DecidirAsync(
                CrearSolicitudIntencion(),
                CancellationToken.None);

        Assert.Equal(
            AccionContextoTipo.Error,
            resultado.TipoAccion);
        Assert.Equal(1, cliente.SesionesAbortadas);
        Assert.Equal(1, cliente.SesionesEliminadas);
        registroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task Compactar_LimiteInicial_DebeCompactarJerarquicamente()
    {
        ClienteOpenCodeSecuenciaPrueba cliente = new();
        cliente.AgregarRespuesta(CrearFalloLimiteVentana());
        cliente.AgregarRespuesta(
            CrearRespuestaCompactacion("resumen uno"));
        cliente.AgregarRespuesta(
            CrearRespuestaCompactacion("resumen dos"));
        cliente.AgregarRespuesta(
            CrearRespuestaCompactacion("resumen final"));
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeIntencionContextoServicio servicio = new(
            cliente,
            CrearAdaptador(),
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(
                registroLogger));
        SolicitudCompactacionIntencionContexto solicitud =
            CrearSolicitudCompactacion();

        ResultadoCompactacionIntencionContexto resultado =
            await servicio.CompactarAsync(
                solicitud,
                CancellationToken.None);

        Assert.True(resultado.Exitoso);
        Assert.Equal("resumen final", resultado.Contenido);
        Assert.Equal(
            4,
            resultado.InformacionesTecnicasLlamadasIA.Count);
        Assert.Equal(4, cliente.MensajesEnviados);
        Assert.Equal(4, cliente.SesionesEliminadas);
        Assert.All(
            cliente.SolicitudesMensaje,
            mensaje =>
            {
                Assert.Equal(
                    "mensajeria-contexto",
                    mensaje.Agente);
                Assert.All(
                    mensaje.Herramientas,
                    herramienta => Assert.False(
                        herramienta.Value));
            });
        registroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task Compactar_EntradaIndividualExcedeVentana_DebeFallarSinDividirla()
    {
        ClienteOpenCodeSecuenciaPrueba cliente = new();
        cliente.AgregarRespuesta(CrearFalloLimiteVentana());
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeIntencionContextoServicio servicio = new(
            cliente,
            CrearAdaptador(),
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(
                registroLogger));
        SolicitudCompactacionIntencionContexto solicitud =
            CrearSolicitudCompactacion();
        solicitud.MetadataEntradasContextoIA =
        [
            solicitud.MetadataEntradasContextoIA[0]
        ];

        ResultadoCompactacionIntencionContexto resultado =
            await servicio.CompactarAsync(
                solicitud,
                CancellationToken.None);

        Assert.False(resultado.Exitoso);
        Assert.Contains(
            "entrada individual",
            resultado.Error,
            StringComparison.OrdinalIgnoreCase);
        Assert.Single(cliente.SolicitudesMensaje);
        registroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task CompactarAsync_ConMultimediaYReasoning_NoDebeFiltrarClavesNiReasoning()
    {
        ClienteOpenCodeSecuenciaPrueba cliente = new();
        cliente.AgregarRespuesta(CrearRespuestaCompactacion("resumen"));
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeIntencionContextoServicio servicio = new(
            cliente,
            CrearAdaptador(),
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(
                registroLogger));
        MetadataEntradaContextoIA entradaMultimedia = CrearEntrada(
            1,
            "tool",
            "resultado_comando",
            "[doc-1] documento (pdf)");
        entradaMultimedia.ToolCallID = "call-doc-1";
        entradaMultimedia.ElementosMultimedia =
        [
            new ElementoMultimediaContexto
            {
                Orden = 1,
                Identificador = "doc-1",
                TipoMensaje = "documento",
                Mime = "application/pdf",
                Extension = "pdf",
                Proveedor = "s3-privado",
                Clave = "tenants/99/secreto.pdf"
            }
        ];
        MetadataEntradaContextoIA entradaDecision = CrearEntrada(
            2,
            "assistant",
            "decision_comando",
            "decision");
        entradaDecision.InformacionTecnicaLlamadaIA = new InformacionTecnicaLlamadaIAContexto
        {
            Reasoning = "cadena de pensamiento privada",
            ReasoningDetailsJson = "[{\"signature\":\"sig-abc\"}]"
        };
        SolicitudCompactacionIntencionContexto solicitud = new()
        {
            Solicitud = CrearSolicitudContexto(),
            Iteracion = 3,
            MetadataEntradasContextoIA = [entradaMultimedia, entradaDecision]
        };

        ResultadoCompactacionIntencionContexto resultado =
            await servicio.CompactarAsync(
                solicitud,
                CancellationToken.None);

        Assert.True(resultado.Exitoso);
        DTOOpenCodeMensajeSolicitud solicitudCapturada =
            Assert.Single(cliente.SolicitudesMensaje);
        string contenidoEnviado = solicitudCapturada.Partes[0].Texto;
        Assert.Contains("[doc-1] documento (pdf)", contenidoEnviado);
        Assert.DoesNotContain("tenants/99/secreto.pdf", contenidoEnviado);
        Assert.DoesNotContain("s3-privado", contenidoEnviado);
        Assert.DoesNotContain("cadena de pensamiento privada", contenidoEnviado);
        Assert.DoesNotContain("sig-abc", contenidoEnviado);
        Assert.DoesNotContain(
            "reasoningDetails",
            contenidoEnviado,
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            "\"reasoning\"",
            contenidoEnviado,
            StringComparison.OrdinalIgnoreCase);
        registroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task Decision_LimiteVentanaManual_NoDebeOfrecerseEnPromptYDebeRechazarseComoError()
    {
        ClienteOpenCodeSecuenciaPrueba cliente = new();
        cliente.AgregarRespuesta(
            CrearRespuestaExitosa(
                "{\"accion\":\"limite_ventana\",\"motivo\":\"usuario pidió reiniciar memoria\"}"));
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeIntencionContextoServicio servicio = new(
            cliente,
            CrearAdaptador(),
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(
                registroLogger));

        ResultadoIntencionContexto resultado =
            await servicio.DecidirAsync(
                CrearSolicitudIntencion(),
                CancellationToken.None);

        DTOOpenCodeMensajeSolicitud solicitudCapturada =
            Assert.Single(cliente.SolicitudesMensaje);
        Assert.DoesNotContain("limite_ventana", solicitudCapturada.Sistema);
        Assert.Equal(AccionContextoTipo.Error, resultado.TipoAccion);
        Assert.NotEqual(
            AccionContextoTipo.LimiteVentanaAlcanzado,
            resultado.TipoAccion);
        registroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task DecidirAsync_SinLimitesEnBuilder_DebeAutodescubrirAl80PorCientoConCacheSingleton()
    {
        ConfiguracionIntencionOpenCode configuracion = new(
            PromptAgentePrueba,
            "ventas");
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador(configuracion);
        ClienteOpenCodeAutodescubrimientoPrueba cliente = new();
        cliente.ConfigurarDatos(
            "ventas",
            "anthropic",
            "claude-sonnet",
            200_000);
        cliente.AgregarRespuesta(CrearRespuestaExitosa(
            "{\"accion\":\"no_responder\",\"motivo\":\"turno uno\"}"));
        cliente.AgregarRespuesta(CrearRespuestaExitosa(
            "{\"accion\":\"no_responder\",\"motivo\":\"turno dos\"}"));
        CacheVentanaAgenteOpenCode cacheVentana = new();
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeIntencionContextoServicio servicioTurnoUno = new(
            cliente,
            adaptador,
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(registroLogger),
            configuracion,
            cacheVentana);
        OpenCodeIntencionContextoServicio servicioTurnoDos = new(
            cliente,
            adaptador,
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(registroLogger),
            configuracion,
            cacheVentana);

        ResultadoIntencionContexto resultadoTurnoUno =
            await servicioTurnoUno.DecidirAsync(
                CrearSolicitudConHistorialPrevio(150_000),
                CancellationToken.None);

        Assert.Equal(AccionContextoTipo.NoResponder, resultadoTurnoUno.TipoAccion);
        Assert.Equal(1, cliente.MensajesEnviados);

        ResultadoIntencionContexto resultadoTurnoDos =
            await servicioTurnoDos.DecidirAsync(
                CrearSolicitudConHistorialPrevio(160_000),
                CancellationToken.None);

        Assert.Equal(
            AccionContextoTipo.LimiteVentanaAlcanzado,
            resultadoTurnoDos.TipoAccion);
        Assert.Equal(
            DeteccionLimiteVentanaContextoTipo.Estimado,
            resultadoTurnoDos.DeteccionLimiteVentana);
        Assert.Equal(1, cliente.MensajesEnviados);
        Assert.Equal(1, cliente.SesionesCreadas);
        Assert.Equal(1, cliente.LlamadasObtenerAgentes);
        Assert.Equal(1, cliente.LlamadasObtenerProveedores);
    }

    [Fact]
    public async Task DecidirAsync_FalloHttpEnAutodescubrimiento_DebeLoguearWarningYDegradarConSeguridad()
    {
        ConfiguracionIntencionOpenCode configuracion = new(
            PromptAgentePrueba,
            "ventas");
        ClienteOpenCodeAutodescubrimientoPrueba cliente = new();
        cliente.ConfigurarDatos(
            "ventas",
            "anthropic",
            "claude-sonnet",
            200_000);
        cliente.FallarProveedores = true;
        cliente.AgregarRespuesta(CrearRespuestaExitosa(
            "{\"accion\":\"no_responder\",\"motivo\":\"degradado\"}"));
        CacheVentanaAgenteOpenCode cacheVentana = new();
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeIntencionContextoServicio servicio = new(
            cliente,
            CrearAdaptador(configuracion),
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(registroLogger),
            configuracion,
            cacheVentana);

        ResultadoIntencionContexto resultado = await servicio.DecidirAsync(
            CrearSolicitudConHistorialPrevio(150_000),
            CancellationToken.None);

        Assert.Equal(AccionContextoTipo.NoResponder, resultado.TipoAccion);
        Assert.Contains(
            registroLogger.Entradas,
            entrada => entrada.Nivel == LogLevel.Warning);
        registroLogger.AssertSinErrores();
    }

    [Fact]
    public async Task DecidirAsync_PrioridadBuilderSobreAutodescubrimiento_DebeRespetarLimiteExplicitoSinConsultarRed()
    {
        ConfiguracionIntencionOpenCode configuracionCompactacion = new(
            PromptAgentePrueba,
            "ventas")
        {
            LimiteTokensCompactacion = 10_000
        };
        ClienteOpenCodeAutodescubrimientoPrueba clienteCompactacion = new();
        clienteCompactacion.ConfigurarDatos(
            "ventas",
            "anthropic",
            "claude-sonnet",
            200_000);
        clienteCompactacion.AgregarRespuesta(CrearRespuestaExitosa(
            "{\"accion\":\"no_responder\",\"motivo\":\"no deberia llamar\"}"));
        RegistroLoggerPrueba registroCompactacion = new();
        OpenCodeIntencionContextoServicio servicioCompactacion = new(
            clienteCompactacion,
            CrearAdaptador(configuracionCompactacion),
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(registroCompactacion),
            configuracionCompactacion,
            new CacheVentanaAgenteOpenCode());

        ResultadoIntencionContexto resultadoCompactacion =
            await servicioCompactacion.DecidirAsync(
                CrearSolicitudConHistorialPrevio(10_000),
                CancellationToken.None);

        Assert.Equal(
            AccionContextoTipo.LimiteVentanaAlcanzado,
            resultadoCompactacion.TipoAccion);
        Assert.Equal(
            DeteccionLimiteVentanaContextoTipo.Estimado,
            resultadoCompactacion.DeteccionLimiteVentana);
        Assert.Equal(0, clienteCompactacion.LlamadasObtenerAgentes);
        Assert.Equal(0, clienteCompactacion.LlamadasObtenerProveedores);

        ConfiguracionIntencionOpenCode configuracionVentana = new(
            PromptAgentePrueba,
            "ventas")
        {
            LimiteVentanaTokens = 100_000
        };
        ClienteOpenCodeAutodescubrimientoPrueba clienteVentana = new();
        clienteVentana.ConfigurarDatos(
            "ventas",
            "anthropic",
            "claude-sonnet",
            200_000);
        clienteVentana.AgregarRespuesta(CrearRespuestaExitosa(
            "{\"accion\":\"no_responder\",\"motivo\":\"no deberia llamar\"}"));
        RegistroLoggerPrueba registroVentana = new();
        OpenCodeIntencionContextoServicio servicioVentana = new(
            clienteVentana,
            CrearAdaptador(configuracionVentana),
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(registroVentana),
            configuracionVentana,
            new CacheVentanaAgenteOpenCode());

        ResultadoIntencionContexto resultadoVentana =
            await servicioVentana.DecidirAsync(
                CrearSolicitudConHistorialPrevio(80_000),
                CancellationToken.None);

        Assert.Equal(
            AccionContextoTipo.LimiteVentanaAlcanzado,
            resultadoVentana.TipoAccion);
        Assert.Equal(
            DeteccionLimiteVentanaContextoTipo.Estimado,
            resultadoVentana.DeteccionLimiteVentana);
        Assert.Equal(0, clienteVentana.LlamadasObtenerAgentes);
        Assert.Equal(0, clienteVentana.LlamadasObtenerProveedores);
    }

    [Theory]
    [InlineData("ContextOverflowError", """{"message":"context overflow"}""")]
    [InlineData("ProviderError", """{"message":"prompt is too long"}""")]
    [InlineData("ProviderError", """{"responseBody":"maximum context length exceeded"}""")]
    [InlineData("ProviderError", """{"message":"exceeds the context window"}""")]
    public void InterpretarDecision_ErrorProveedorContextOverflowOPromptTooLong_DebeRetornarRechazoProveedor(
        string nombreError,
        string datosJson)
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();
        DTOOpenCodeError errorOpenCode = new()
        {
            Nombre = nombreError,
            Datos = JsonSerializer.Deserialize<JsonElement>(datosJson)
        };
        string respuestaJson = JsonSerializer.Serialize(new
        {
            name = nombreError,
            data = JsonSerializer.Deserialize<JsonElement>(datosJson)
        });
        ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> respuesta =
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Fallo(
                HttpStatusCode.BadRequest,
                "{}",
                respuestaJson,
                "error del proveedor",
                nombreError,
                errorOpenCode);

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            CrearSolicitudIntencion(),
            respuesta);

        Assert.Equal(
            AccionContextoTipo.LimiteVentanaAlcanzado,
            resultado.TipoAccion);
        Assert.Equal(
            DeteccionLimiteVentanaContextoTipo.RechazoProveedor,
            resultado.DeteccionLimiteVentana);
    }

    private static OpenCodeAgenteAdaptador CrearAdaptador()
    {
        return new OpenCodeAgenteAdaptador(
            new ConfiguracionIntencionOpenCode(
                PromptAgentePrueba,
                "mensajeria-contexto")
            {
                Servidor = new Uri("http://opencode:4096"),
                AutenticacionBasica =
                    new ConfiguracionAutenticacionBasicaOpenCode(
                        "opencode",
                        "clave-secreta")
            },
            LectorMensajesSalientesPrueba.Crear());
    }

    private static OpenCodeAgenteAdaptador CrearAdaptador(
        ConfiguracionIntencionOpenCode configuracion)
    {
        return new OpenCodeAgenteAdaptador(
            configuracion,
            LectorMensajesSalientesPrueba.Crear());
    }

    private static SolicitudIntencionContexto CrearSolicitudConHistorialPrevio(
        int totalTokens)
    {
        SolicitudIntencionContexto solicitud = CrearSolicitudIntencion();
        MetadataEntradaContextoIA entradaPrevia = CrearEntrada(
            1,
            "assistant",
            "respuesta_final",
            "respuesta previa");
        entradaPrevia.IDProcesamientoInternoMensaje = 999;
        entradaPrevia.InformacionTecnicaLlamadaIA =
            new InformacionTecnicaLlamadaIAContexto
            {
                TotalTokens = totalTokens
            };
        MetadataEntradaContextoIA entradaActual = CrearEntrada(
            2,
            "user",
            "mensaje_entrada",
            "turno actual");
        solicitud.MetadataEntradasContextoIA =
        [
            entradaPrevia,
            entradaActual
        ];
        return solicitud;
    }

    private static SolicitudIntencionContexto CrearSolicitudIntencion()
    {
        return new SolicitudIntencionContexto
        {
            Solicitud = CrearSolicitudContexto(),
            Iteracion = 1,
            Comandos =
            [
                new ComandoContexto
                {
                    Codigo = "pedido consultar",
                    Descripcion = "Consulta un pedido",
                    Alcance = "Prueba",
                    ReglasUso = "Requiere pedido",
                    Parametros = new Dictionary<string, string>
                    {
                        ["pedido"] = "Numero de pedido"
                    }
                }
            ],
            MetadataEntradasContextoIA =
            [
                CrearEntrada(
                    1,
                    "user",
                    "mensaje_entrada",
                    "Consulta el pedido 54013")
            ]
        };
    }

    private static SolicitudIntencionContexto CrearSolicitudIntencionConParametros(
        params string[] nombresParametros)
    {
        SolicitudIntencionContexto solicitud = CrearSolicitudIntencion();
        solicitud.Comandos[0].Parametros = nombresParametros.ToDictionary(
            nombre => nombre,
            nombre => $"Descripcion de {nombre}",
            StringComparer.Ordinal);
        return solicitud;
    }

    private static SolicitudContextoConversacion CrearSolicitudContexto()
    {
        return new SolicitudContextoConversacion
        {
            IDProcesamientoInternoMensaje = 1,
            IDsProcesamientosInternosMensaje = [1],
            IDMensaje = 2,
            IDConversacion = 3,
            IDLineaConversacion = 4,
            IDCuentaCanal = 5,
            TipoMensaje = "texto",
            Contenido = "Consulta el pedido 54013",
            FechaMensaje = new DateTime(2026, 7, 15, 10, 0, 0)
        };
    }

    private static MetadataEntradaContextoIA CrearEntrada(
        int orden,
        string rol,
        string tipo,
        string contenido)
    {
        return new MetadataEntradaContextoIA
        {
            ID = orden,
            IDLineaConversacion = 4,
            IDMensaje = 2,
            IDProcesamientoInternoMensaje = 1,
            Orden = orden,
            IDRolContextoIA = rol,
            IDTipoEntradaContextoIA = tipo,
            Contenido = contenido,
            FechaEntrada = new DateTime(
                2026,
                7,
                15,
                10,
                orden,
                0)
        };
    }

    private static SolicitudCompactacionIntencionContexto
        CrearSolicitudCompactacion()
    {
        return new SolicitudCompactacionIntencionContexto
        {
            Solicitud = CrearSolicitudContexto(),
            Iteracion = 2,
            MetadataEntradasContextoIA =
            [
                CrearEntrada(
                    1,
                    "user",
                    "mensaje_entrada",
                    "entrada uno"),
                CrearEntrada(
                    2,
                    "assistant",
                    "respuesta_final",
                    "entrada dos")
            ]
        };
    }

    private static ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>
        CrearRespuestaExitosa(
            string? contenido,
            string idMensaje = "msg-assistant")
    {
        DTOOpenCodeRespuestaMensaje respuesta = new()
        {
            Informacion = new DTOOpenCodeMensajeAsistente
            {
                ID = idMensaje,
                IDSesion = "sesion-1",
                Rol = "assistant",
                IDProveedor = "openrouter",
                IDModelo = "minimax/minimax-m3",
                RazonFinalizacion = "stop",
                Tokens = new DTOOpenCodeTokens
                {
                    Entrada = 10,
                    Salida = 20,
                    Razonamiento = 7,
                    Cache = new DTOOpenCodeTokensCache
                    {
                        Lectura = 4,
                        Escritura = 2
                    }
                }
            },
            Partes =
            [
                new DTOOpenCodeParte
                {
                    ID = "reasoning-1",
                    Tipo = "reasoning",
                    Texto = "razonamiento uno"
                },
                new DTOOpenCodeParte
                {
                    ID = "reasoning-2",
                    Tipo = "reasoning",
                    Texto = "razonamiento dos"
                },
                new DTOOpenCodeParte
                {
                    ID = "finish-1",
                    Tipo = "step-finish",
                    Razon = "stop"
                },
                new DTOOpenCodeParte
                {
                    ID = "text-1",
                    Tipo = "text",
                    Texto = contenido
                }
            ]
        };

        return ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Exito(
            HttpStatusCode.OK,
            respuesta,
            "{\"request\":true}",
            JsonSerializer.Serialize(respuesta));
    }

    private static ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>
        CrearRespuestaCompactacion(string contenido)
    {
        return CrearRespuestaExitosa(
            JsonSerializer.Serialize(new
            {
                contenido
            }));
    }

    private static ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>
        CrearFalloLimiteVentana()
    {
        DTOOpenCodeError error = new()
        {
            Nombre = "ProviderError",
            Datos = JsonSerializer.SerializeToElement(new
            {
                code = "context_length_exceeded",
                message = "context too long"
            })
        };
        return ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Fallo(
            HttpStatusCode.BadRequest,
            "{}",
            JsonSerializer.Serialize(error),
            "context too long",
            "ProviderError",
            error);
    }

    private static string CrearRespuestaCuatroBotones()
    {
        return JsonSerializer.Serialize(new
        {
            accion = "responder",
            mensajes = new[]
            {
                new
                {
                    tipoMensaje = "botones",
                    contenido = "Elige una opcion",
                    botones = new[]
                    {
                        new { id = "uno", titulo = "Uno" },
                        new { id = "dos", titulo = "Dos" },
                        new { id = "tres", titulo = "Tres" },
                        new { id = "cuatro", titulo = "Cuatro" }
                    }
                }
            }
        });
    }

    private static string CrearRespuestaMensajeJson(
        string contenido)
    {
        return JsonSerializer.Serialize(new
        {
            info = new
            {
                id = "msg-1",
                sessionID = "sesion-1",
                role = "assistant",
                providerID = "openrouter",
                modelID = "minimax/minimax-m3",
                finish = "stop",
                tokens = new
                {
                    input = 1,
                    output = 2,
                    reasoning = 0
                }
            },
            parts = new[]
            {
                new
                {
                    id = "parte-1",
                    type = "text",
                    text = contenido
                }
            }
        });
    }

    private sealed record PeticionHttpPrueba(
        HttpMethod Metodo,
        Uri Uri,
        AuthenticationHeaderValue? Autorizacion,
        string Cuerpo);

    private sealed class ManejadorHttpSecuenciaPrueba
        : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> respuestas = new();

        public List<PeticionHttpPrueba> Peticiones { get; } = [];

        public void AgregarRespuesta(
            HttpStatusCode codigoEstado,
            string contenido)
        {
            respuestas.Enqueue(new HttpResponseMessage(codigoEstado)
            {
                Content = new StringContent(
                    contenido,
                    Encoding.UTF8,
                    "application/json")
            });
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string cuerpo = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(
                    cancellationToken);
            Peticiones.Add(new PeticionHttpPrueba(
                request.Method,
                request.RequestUri!,
                request.Headers.Authorization,
                cuerpo));
            return respuestas.Dequeue();
        }
    }

    private sealed class ManejadorHttpEsperaPrueba
        : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Task.Delay(
                Timeout.InfiniteTimeSpan,
                cancellationToken);
            throw new InvalidOperationException(
                "La espera HTTP debio cancelarse.");
        }
    }

    private sealed class ClienteOpenCodeSecuenciaPrueba
        : IOpenCodeCliente
    {
        private readonly Queue<
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>>
            respuestas = new();
        private int secuenciaSesion;

        public int SesionesCreadas { get; private set; }
        public int MensajesEnviados { get; private set; }
        public int SesionesAbortadas { get; private set; }
        public int SesionesEliminadas { get; private set; }
        public bool FallarAbortar { get; init; }
        public List<DTOOpenCodeMensajeSolicitud> SolicitudesMensaje
        { get; } = [];

        public void AgregarRespuesta(
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>
                respuesta)
        {
            respuestas.Enqueue(respuesta);
        }

        public Task<ResultadoOpenCodeCliente<DTOOpenCodeSesion>>
            CrearSesionAsync(
                DTOOpenCodeCrearSesionSolicitud solicitud,
                CancellationToken cancellationToken)
        {
            SesionesCreadas++;
            secuenciaSesion++;
            DTOOpenCodeSesion sesion = new()
            {
                ID = $"sesion-{secuenciaSesion}",
                Titulo = solicitud.Titulo
            };
            return Task.FromResult(
                ResultadoOpenCodeCliente<DTOOpenCodeSesion>.Exito(
                    HttpStatusCode.OK,
                    sesion,
                    JsonSerializer.Serialize(solicitud),
                    JsonSerializer.Serialize(sesion)));
        }

        public Task<
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>>
            EnviarMensajeAsync(
                string idSesion,
                DTOOpenCodeMensajeSolicitud solicitud,
                CancellationToken cancellationToken)
        {
            MensajesEnviados++;
            SolicitudesMensaje.Add(solicitud);
            return Task.FromResult(respuestas.Dequeue());
        }

        public Task<ResultadoOpenCodeCliente<bool>>
            AbortarSesionAsync(
                string idSesion,
                CancellationToken cancellationToken)
        {
            SesionesAbortadas++;
            if (FallarAbortar)
            {
                return Task.FromResult(
                    ResultadoOpenCodeCliente<bool>.Fallo(
                        HttpStatusCode.InternalServerError,
                        string.Empty,
                        "{\"error\":\"fallo abortar\"}",
                        "fallo abortar",
                        "server_error"));
            }

            return Task.FromResult(
                ResultadoOpenCodeCliente<bool>.Exito(
                    HttpStatusCode.OK,
                    true,
                    string.Empty,
                    "true"));
        }

        public Task<ResultadoOpenCodeCliente<bool>>
            EliminarSesionAsync(
                string idSesion,
                CancellationToken cancellationToken)
        {
            SesionesEliminadas++;
            return Task.FromResult(
                ResultadoOpenCodeCliente<bool>.Exito(
                    HttpStatusCode.OK,
                    true,
                    string.Empty,
                    "true"));
        }
    }

    private sealed class ClienteOpenCodeAutodescubrimientoPrueba
        : IOpenCodeCliente
    {
        private readonly Queue<
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>>
            respuestas = new();
        private int secuenciaSesion;

        public List<DTOOpenCodeAgenteInfo> Agentes { get; set; } = [];
        public DTOOpenCodeProveedoresInfo Proveedores { get; set; } = new();
        public bool FallarProveedores { get; set; }
        public int LlamadasObtenerAgentes { get; private set; }
        public int LlamadasObtenerProveedores { get; private set; }
        public int SesionesCreadas { get; private set; }
        public int MensajesEnviados { get; private set; }
        public int SesionesAbortadas { get; private set; }
        public int SesionesEliminadas { get; private set; }

        public void ConfigurarDatos(
            string nombreAgente,
            string proveedorID,
            string modeloID,
            int contexto)
        {
            Agentes =
            [
                new DTOOpenCodeAgenteInfo
                {
                    Nombre = nombreAgente,
                    Modelo = new DTOOpenCodeModeloAgenteInfo
                    {
                        ProveedorID = proveedorID,
                        ModeloID = modeloID
                    }
                }
            ];
            Proveedores = new DTOOpenCodeProveedoresInfo
            {
                Todos =
                [
                    new DTOOpenCodeProveedorInfo
                    {
                        ID = proveedorID,
                        Modelos = new Dictionary<string, DTOOpenCodeModeloProveedorInfo>
                        {
                            [modeloID] = new DTOOpenCodeModeloProveedorInfo
                            {
                                Limite = new DTOOpenCodeLimiteModeloInfo
                                {
                                    Contexto = contexto
                                }
                            }
                        }
                    }
                ],
                Predeterminados = new Dictionary<string, string>
                {
                    [proveedorID] = modeloID
                }
            };
        }

        public void AgregarRespuesta(
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>
                respuesta)
        {
            respuestas.Enqueue(respuesta);
        }

        public Task<ResultadoOpenCodeCliente<DTOOpenCodeSesion>>
            CrearSesionAsync(
                DTOOpenCodeCrearSesionSolicitud solicitud,
                CancellationToken cancellationToken)
        {
            SesionesCreadas++;
            secuenciaSesion++;
            DTOOpenCodeSesion sesion = new()
            {
                ID = $"sesion-{secuenciaSesion}",
                Titulo = solicitud.Titulo
            };
            return Task.FromResult(
                ResultadoOpenCodeCliente<DTOOpenCodeSesion>.Exito(
                    HttpStatusCode.OK,
                    sesion,
                    JsonSerializer.Serialize(solicitud),
                    JsonSerializer.Serialize(sesion)));
        }

        public Task<
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>>
            EnviarMensajeAsync(
                string idSesion,
                DTOOpenCodeMensajeSolicitud solicitud,
                CancellationToken cancellationToken)
        {
            MensajesEnviados++;
            return Task.FromResult(respuestas.Dequeue());
        }

        public Task<ResultadoOpenCodeCliente<bool>>
            AbortarSesionAsync(
                string idSesion,
                CancellationToken cancellationToken)
        {
            SesionesAbortadas++;
            return Task.FromResult(
                ResultadoOpenCodeCliente<bool>.Exito(
                    HttpStatusCode.OK,
                    true,
                    string.Empty,
                    "true"));
        }

        public Task<ResultadoOpenCodeCliente<bool>>
            EliminarSesionAsync(
                string idSesion,
                CancellationToken cancellationToken)
        {
            SesionesEliminadas++;
            return Task.FromResult(
                ResultadoOpenCodeCliente<bool>.Exito(
                    HttpStatusCode.OK,
                    true,
                    string.Empty,
                    "true"));
        }

        public Task<
            ResultadoOpenCodeCliente<List<DTOOpenCodeAgenteInfo>>>
            ObtenerAgentesAsync(CancellationToken cancellationToken)
        {
            LlamadasObtenerAgentes++;
            return Task.FromResult(
                ResultadoOpenCodeCliente<List<DTOOpenCodeAgenteInfo>>.Exito(
                    HttpStatusCode.OK,
                    Agentes,
                    string.Empty,
                    string.Empty));
        }

        public Task<
            ResultadoOpenCodeCliente<DTOOpenCodeProveedoresInfo>>
            ObtenerProveedoresAsync(CancellationToken cancellationToken)
        {
            LlamadasObtenerProveedores++;
            if (FallarProveedores)
            {
                return Task.FromResult(
                    ResultadoOpenCodeCliente<DTOOpenCodeProveedoresInfo>.Fallo(
                        HttpStatusCode.InternalServerError,
                        string.Empty,
                        "{\"error\":\"fallo proveedores\"}",
                        "fallo proveedores",
                        "server_error"));
            }

            return Task.FromResult(
                ResultadoOpenCodeCliente<DTOOpenCodeProveedoresInfo>.Exito(
                    HttpStatusCode.OK,
                    Proveedores,
                    string.Empty,
                    string.Empty));
        }
    }
}
