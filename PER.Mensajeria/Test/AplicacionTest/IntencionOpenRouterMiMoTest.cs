using System.Net;
using System.Text.Json;
using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;
using PER.Mensajeria.Entidad.DTO.IntencionOpenRouter;

namespace AplicacionTest;

/// <summary>
/// Pruebas unitarias del adaptador de MiMo. Comparten la logica comun de
/// <see cref="OpenRouterModeloAdaptador"/>; aqui se comprueba que la
/// configuracion del modelo y los parametros enviados son los de MiMo.
/// </summary>
public class IntencionOpenRouterMiMoTest
{
    private const string PromptAgentePrueba = "Eres un agente de prueba especializado en pedidos.";

    [Fact]
    public void AdaptadorMiMo_SolicitudDecision_DebeUsarModeloProveedorYToolsSinFormatoForzado()
    {
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();
        ConfiguracionMiMoOpenRouter configuracion = new(PromptAgentePrueba);

        DTOOpenRouterSolicitudChat resultado = adaptador.CrearSolicitudDecision(CrearSolicitudIntencion());

        Assert.Equal("xiaomi/mimo-v2.6-flash", resultado.Modelo);
        Assert.Equal(1_048_576, configuracion.LimiteVentanaTokens);
        Assert.Equal(30000, resultado.MaximoTokens);
        Assert.Equal("auto", resultado.EleccionHerramienta);
        Assert.False(resultado.LlamadasHerramientasParalelas);
        Assert.Null(resultado.FormatoRespuesta);
        Assert.Equal(["xiaomi"], resultado.Proveedor?.Solo);
        Assert.Equal(2, resultado.Herramientas?.Count);
        Assert.Equal("comando_pedido_consultar", resultado.Herramientas![0].Funcion.Nombre);
        Assert.Equal("contexto_consultar_mensajes_linea_anterior", resultado.Herramientas[1].Funcion.Nombre);
        Assert.Contains(PromptAgentePrueba, resultado.Mensajes[0].Contenido);
    }

    [Fact]
    public void AdaptadorMiMo_SolicitudCompactacion_DebeMantenerFormatoJson()
    {
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();
        SolicitudCompactacionIntencionContexto solicitud = new()
        {
            Solicitud = CrearSolicitudContexto(),
            Iteracion = 1
        };

        DTOOpenRouterSolicitudChat resultado = adaptador.CrearSolicitudCompactacion(
            solicitud,
            ["fragmento"]);

        Assert.Equal("xiaomi/mimo-v2.6-flash", resultado.Modelo);
        Assert.Equal(["xiaomi"], resultado.Proveedor?.Solo);
        Assert.Null(resultado.Herramientas);
        Assert.Null(resultado.LlamadasHerramientasParalelas);
        Assert.Equal("json_object", resultado.FormatoRespuesta?.Tipo);
    }

    [Fact]
    public void CapacidadesMiMo_DebeDeclararImagenAudioYVideoSinDocumentos()
    {
        ConfiguracionMiMoOpenRouter configuracion = new(PromptAgentePrueba);

        Assert.True(configuracion.Capacidades.Imagen);
        Assert.True(configuracion.Capacidades.Audio);
        Assert.True(configuracion.Capacidades.Video);
        Assert.False(configuracion.Capacidades.Documento);
    }

    [Fact]
    public void AdaptadorMiMo_InterpretarDecision_ToolCall_DebeMapearComandoYAdaptador()
    {
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            CrearSolicitudIntencion(),
            CrearRespuestaTool(
                "call_62945625e9194c018b58933d",
                "comando_pedido_consultar",
                "{\"pedido\":\"54013\"}"));

        Assert.Equal(AccionContextoTipo.Comando, resultado.TipoAccion);
        Assert.Equal("pedido consultar", resultado.CodigoComando);
        Assert.Equal("call_62945625e9194c018b58933d", resultado.ToolCallID);
        Assert.Equal("54013", resultado.ParametrosComando["pedido"]);
        Assert.Equal(nameof(MiMoOpenRouterAdaptador), resultado.InformacionTecnicaLlamadaIA.Adaptador);
        Assert.Equal("xiaomi/mimo-v2.6-flash", resultado.InformacionTecnicaLlamadaIA.Modelo);
        Assert.Equal("Xiaomi", resultado.InformacionTecnicaLlamadaIA.Proveedor);
        Assert.Equal("razonamiento", resultado.InformacionTecnicaLlamadaIA.Reasoning);
    }

    [Fact]
    public void AdaptadorMiMo_InterpretarDecision_RespuestaTerminal_DebeMapearAccion()
    {
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            CrearSolicitudIntencion(),
            CrearRespuestaTerminal(
                "{\"accion\":\"responder\",\"mensajes\":[{\"tipoMensaje\":\"texto\",\"contenido\":\"Pedido listo\"}]}"));

        Assert.Equal(AccionContextoTipo.Responder, resultado.TipoAccion);
        Assert.Equal("Pedido listo", Assert.Single(resultado.MensajesSalientes).Contenido);
    }

    [Fact]
    public void AdaptadorMiMo_InterpretarDecision_SalidaInvalida_DebeRetornarSalidaInvalida()
    {
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();
        string contenido = JsonSerializer.Serialize(new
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

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            CrearSolicitudIntencion(),
            CrearRespuestaTerminal(contenido));

        Assert.Equal(AccionContextoTipo.SalidaInvalida, resultado.TipoAccion);
        Assert.Contains(
            "Se requieren entre 1 y 3 botones",
            resultado.Error,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            resultado.ErroresValidacionSalida,
            error => error.Contains("Se requieren entre 1 y 3 botones", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AdaptadorMiMo_RespuestaVacia_DebeSerSalidaInvalida(string? contenido)
    {
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            CrearSolicitudIntencion(),
            CrearRespuestaTerminal(contenido));

        Assert.Equal(AccionContextoTipo.SalidaInvalida, resultado.TipoAccion);
        Assert.Contains("La respuesta llegó vacía", resultado.Error, StringComparison.Ordinal);
        Assert.Contains(
            resultado.ErroresValidacionSalida,
            error => error.Contains("La respuesta llegó vacía", StringComparison.Ordinal));
    }

    private static MiMoOpenRouterAdaptador CrearAdaptador()
    {
        return new MiMoOpenRouterAdaptador(
            new ConfiguracionMiMoOpenRouter(PromptAgentePrueba)
            {
                Temperatura = 0,
                MaximoLlamadasCompactacion = 10
            },
            LectorMensajesSalientesPrueba.Crear());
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
                new MetadataEntradaContextoIA
                {
                    ID = 1,
                    Orden = 1,
                    IDRolContextoIA = "user",
                    IDTipoEntradaContextoIA = "mensaje_entrada",
                    Contenido = "Consulta el pedido 54013",
                    FechaEntrada = new DateTime(2026, 11, 5, 10, 0, 0)
                }
            ]
        };
    }

    private static SolicitudContextoConversacion CrearSolicitudContexto()
    {
        return new SolicitudContextoConversacion
        {
            IDProcesamientoInternoMensaje = 1,
            IDMensaje = 2,
            IDConversacion = 3,
            IDLineaConversacion = 4,
            IDCuentaCanal = 5,
            TipoMensaje = "texto",
            Contenido = "Consulta el pedido 54013",
            FechaMensaje = new DateTime(2026, 11, 5, 10, 0, 0)
        };
    }

    private static ResultadoOpenRouterCliente CrearRespuestaTool(
        string id,
        string nombre,
        string argumentos)
    {
        DTOOpenRouterRespuestaChat respuesta = new()
        {
            Modelo = "xiaomi/mimo-v2.6-flash",
            Proveedor = "Xiaomi",
            Elecciones =
            [
                new DTOOpenRouterEleccion
                {
                    RazonFinalizacion = "tool_calls",
                    RazonFinalizacionNativa = "tool_calls",
                    Mensaje = new DTOOpenRouterMensaje
                    {
                        Rol = "assistant",
                        Razonamiento = "razonamiento",
                        DetallesRazonamiento = JsonSerializer.SerializeToElement(new[]
                        {
                            new { type = "reasoning.text", text = "detalle" }
                        }),
                        LlamadasHerramientas =
                        [
                            new DTOOpenRouterLlamadaHerramienta
                            {
                                ID = id,
                                Funcion = new DTOOpenRouterFuncion
                                {
                                    Nombre = nombre,
                                    Argumentos = argumentos
                                }
                            }
                        ]
                    }
                }
            ],
            Uso = new DTOOpenRouterUso
            {
                TokensPrompt = 10,
                TokensRespuesta = 20,
                TokensTotales = 30
            }
        };

        return ResultadoOpenRouterCliente.Exito(
            HttpStatusCode.OK,
            respuesta,
            "{\"request\":true}",
            "{\"response\":true}");
    }

    private static ResultadoOpenRouterCliente CrearRespuestaTerminal(string? contenido)
    {
        DTOOpenRouterRespuestaChat respuesta = new()
        {
            Modelo = "xiaomi/mimo-v2.6-flash",
            Proveedor = "Xiaomi",
            Elecciones =
            [
                new DTOOpenRouterEleccion
                {
                    RazonFinalizacion = "stop",
                    RazonFinalizacionNativa = "stop",
                    Mensaje = new DTOOpenRouterMensaje
                    {
                        Rol = "assistant",
                        Contenido = contenido
                    }
                }
            ]
        };

        return ResultadoOpenRouterCliente.Exito(
            HttpStatusCode.OK,
            respuesta,
            "{\"request\":true}",
            JsonSerializer.Serialize(respuesta));
    }
}
