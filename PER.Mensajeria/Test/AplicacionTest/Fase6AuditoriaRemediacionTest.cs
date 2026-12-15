using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using AplicacionTest.Infraestructura;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;
using PER.Mensajeria.Entidad.DTO.IntencionOpenCode;
using PER.Mensajeria.Entidad.DTO.IntencionOpenRouter;

namespace AplicacionTest;

public class Fase6AuditoriaRemediacionTest
{
    private const string PromptAgentePrueba =
        "Eres un agente de prueba especializado en pedidos.";

    [Fact]
    public void CalculadorUmbral_LineaRenovadaConCompactacionYDecisionMovida_NoDebeDispararCompactacionInfinita()
    {
        DateTime fechaTurno = new(2026, 7, 15, 10, 4, 0);
        CompactacionContextoConversacion compactacion = new()
        {
            ID = 1,
            Version = 1,
            Contenido = "resumen",
            FechaCreacion = new DateTime(2026, 7, 15, 10, 5, 0)
        };
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            20,
            20,
            compactacion,
            CrearEntrada(
                1,
                20,
                20,
                1,
                "mensaje_entrada",
                "mensaje del turno",
                fechaTurno,
                new InformacionTecnicaLlamadaIAContexto { TotalTokens = 81_000 }),
            CrearEntrada(
                2,
                20,
                20,
                2,
                "decision_comando",
                "{\"accion\":\"comando\"}",
                fechaTurno,
                new InformacionTecnicaLlamadaIAContexto { TotalTokens = 81_000 }));

        bool debeCompactar = CalculadorUmbralVentanaContexto.DebeCompactarAntesDeDecidir(
            solicitud,
            80_000,
            out _);

        Assert.False(debeCompactar);
    }

    [Fact]
    public void CalculadorUmbral_MedicionAnteriorACompactacionInicial_DebeIgnorarTokensObsoletos()
    {
        CompactacionContextoConversacion compactacion = new()
        {
            ID = 1,
            Version = 1,
            Contenido = "resumen",
            FechaCreacion = new DateTime(2026, 7, 15, 10, 10, 0)
        };
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            20,
            20,
            compactacion,
            CrearEntrada(
                1,
                20,
                15,
                1,
                "mensaje_entrada",
                "hola",
                new DateTime(2026, 7, 15, 10, 11, 0)),
            CrearEntrada(
                2,
                20,
                20,
                2,
                "decision_comando",
                "{\"accion\":\"comando\",\"codigoComando\":\"pedido consultar\"}",
                new DateTime(2026, 7, 15, 10, 9, 0),
                new InformacionTecnicaLlamadaIAContexto { TotalTokens = 95_000 }));

        bool debeCompactar = CalculadorUmbralVentanaContexto.DebeCompactarAntesDeDecidir(
            solicitud,
            80_000,
            out int tokensEstimados);

        Assert.False(debeCompactar);
        Assert.True(tokensEstimados < 1_000);
    }

    [Fact]
    public void CalculadorUmbral_LineaRenovadaConTurnoActualGrandeYSinTurnosPrevios_NoDebeDispararCompactacionInfinita()
    {
        CompactacionContextoConversacion compactacion = new()
        {
            ID = 1,
            Version = 1,
            Contenido = "resumen",
            FechaCreacion = new DateTime(2026, 7, 15, 10, 5, 0)
        };
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            20,
            20,
            compactacion,
            CrearEntrada(
                1,
                20,
                20,
                1,
                "mensaje_entrada",
                new string('x', 44_000),
                new DateTime(2026, 7, 15, 10, 6, 0)));

        bool debeCompactar = CalculadorUmbralVentanaContexto.DebeCompactarAntesDeDecidir(
            solicitud,
            10_000,
            out _);

        Assert.False(debeCompactar);
    }

    [Fact]
    public void CalculadorUmbral_CicloPrestadoDeOtraLineaSinHistorialPropio_NoDebeUsarTokensDeLineaAnterior()
    {
        InformacionTecnicaLlamadaIAContexto informacion = new() { TotalTokens = 82_000 };
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            20,
            20,
            null,
            CrearEntrada(
                1,
                20,
                20,
                1,
                "mensaje_entrada",
                "mensaje actual",
                new DateTime(2026, 7, 15, 10, 0, 0)),
            CrearEntrada(
                2,
                10,
                5,
                1,
                "mensaje_entrada",
                "mensaje prestado uno",
                new DateTime(2026, 7, 15, 9, 0, 0),
                informacion),
            CrearEntrada(
                3,
                10,
                5,
                2,
                "decision_comando",
                "decision prestada dos",
                new DateTime(2026, 7, 15, 9, 1, 0),
                new InformacionTecnicaLlamadaIAContexto { TotalTokens = 82_000 }));

        bool debeCompactar = CalculadorUmbralVentanaContexto.DebeCompactarAntesDeDecidir(
            solicitud,
            80_000,
            out _);

        Assert.False(debeCompactar);
    }

    [Fact]
    public void CalculadorUmbral_CicloPrestadoEnLineaConHistorialPropio_DebeIgnorarTokensPrestadosYContarCaracteres()
    {
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            20,
            20,
            null,
            CrearEntrada(
                1,
                20,
                15,
                1,
                "mensaje_entrada",
                "previa",
                new DateTime(2026, 7, 15, 10, 0, 0),
                new InformacionTecnicaLlamadaIAContexto { TotalTokens = 5_000 }),
            CrearEntrada(
                2,
                20,
                20,
                2,
                "resultado_consulta_mensajes_linea_anterior",
                "{\"estado\":\"cargada\"}",
                new DateTime(2026, 7, 15, 10, 1, 0)),
            CrearEntrada(
                3,
                10,
                5,
                1,
                "resultado_consulta_mensajes_linea_anterior",
                new string('a', 400),
                new DateTime(2026, 7, 15, 9, 0, 0),
                new InformacionTecnicaLlamadaIAContexto { TotalTokens = 95_000 }));

        bool debeCompactar = CalculadorUmbralVentanaContexto.DebeCompactarAntesDeDecidir(
            solicitud,
            80_000,
            out int tokensEstimados);

        Assert.False(debeCompactar);
        Assert.InRange(tokensEstimados, 5_100, 6_000);
    }

    [Fact]
    public void CalculadorUmbral_EntradasDesordenadas_DebeOrdenarPorOrdenYIDAntesDeCalcular()
    {
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            20,
            20,
            null,
            CrearEntrada(
                20,
                20,
                15,
                2,
                "mensaje_entrada",
                "previa orden dos",
                new DateTime(2026, 7, 15, 10, 2, 0),
                new InformacionTecnicaLlamadaIAContexto { TotalTokens = 90_000 }),
            CrearEntrada(
                10,
                20,
                14,
                1,
                "mensaje_entrada",
                "previa orden uno",
                new DateTime(2026, 7, 15, 10, 1, 0),
                new InformacionTecnicaLlamadaIAContexto { TotalTokens = 10_000 }),
            CrearEntrada(
                30,
                20,
                20,
                3,
                "mensaje_entrada",
                "hola",
                new DateTime(2026, 7, 15, 10, 3, 0)));

        bool debeCompactar = CalculadorUmbralVentanaContexto.DebeCompactarAntesDeDecidir(
            solicitud,
            80_000,
            out int tokensEstimados);

        Assert.True(debeCompactar);
        Assert.True(tokensEstimados >= 90_000);
    }

    [Fact]
    public void CalculadorUmbral_TotalTokensCeroConPromptTokensPositivo_DebeUsarPromptTokens()
    {
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            20,
            20,
            null,
            CrearEntrada(
                1,
                20,
                15,
                1,
                "decision_comando",
                "previa",
                new DateTime(2026, 7, 15, 10, 0, 0),
                new InformacionTecnicaLlamadaIAContexto
                {
                    TotalTokens = 0,
                    PromptTokens = 180_000
                }),
            CrearEntrada(
                2,
                20,
                20,
                2,
                "mensaje_entrada",
                "hola",
                new DateTime(2026, 7, 15, 10, 1, 0)));

        bool debeCompactar = CalculadorUmbralVentanaContexto.DebeCompactarAntesDeDecidir(
            solicitud,
            160_000,
            out int tokensEstimados);

        Assert.True(debeCompactar);
        Assert.True(tokensEstimados >= 180_000);
    }

    [Fact]
    public void CalculadorUmbral_OpenCodeConCachedTokens_DebeSumarCacheLecturaEnEstimacion()
    {
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            20,
            20,
            null,
            CrearEntrada(
                1,
                20,
                15,
                1,
                "decision_comando",
                "previa",
                new DateTime(2026, 7, 15, 10, 0, 0),
                new InformacionTecnicaLlamadaIAContexto
                {
                    Adaptador = nameof(OpenCodeAgenteAdaptador),
                    TotalTokens = 8_500,
                    CachedTokens = 162_000
                }),
            CrearEntrada(
                2,
                20,
                20,
                2,
                "mensaje_entrada",
                "hola",
                new DateTime(2026, 7, 15, 10, 1, 0)));

        bool debeCompactar = CalculadorUmbralVentanaContexto.DebeCompactarAntesDeDecidir(
            solicitud,
            160_000,
            out int tokensEstimados);

        Assert.True(debeCompactar);
        Assert.True(tokensEstimados >= 170_500);
    }

    [Fact]
    public void CalculadorUmbral_OpenRouterConCachedTokens_NoDebeDobleContarCache()
    {
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            20,
            20,
            null,
            CrearEntrada(
                1,
                20,
                15,
                1,
                "decision_comando",
                "previa",
                new DateTime(2026, 7, 15, 10, 0, 0),
                new InformacionTecnicaLlamadaIAContexto
                {
                    Adaptador = nameof(MiniMaxOpenRouterAdaptador),
                    TotalTokens = 100_000,
                    CachedTokens = 80_000
                }),
            CrearEntrada(
                2,
                20,
                20,
                2,
                "mensaje_entrada",
                "hola",
                new DateTime(2026, 7, 15, 10, 1, 0)));

        bool debeCompactar = CalculadorUmbralVentanaContexto.DebeCompactarAntesDeDecidir(
            solicitud,
            150_000,
            out int tokensEstimados);

        Assert.False(debeCompactar);
        Assert.InRange(tokensEstimados, 100_000, 101_000);
    }

    [Fact]
    public void OpenRouterAdaptador_ErrorNoVentanaConTextoContextWindowEnCuerpo_NoDebeRetornarLimiteVentana()
    {
        MiniMaxOpenRouterAdaptador adaptador = new(
            new ConfiguracionMiniMaxOpenRouter(PromptAgentePrueba),
            LectorMensajesSalientesPrueba.Crear());
        ResultadoOpenRouterCliente resultadoCuerpoJson = ResultadoOpenRouterCliente.Fallo(
            HttpStatusCode.OK,
            "{}",
            """{"choices":[{"message":{"content":"el usuario hablo de context window"},"error":{"code":502,"message":"upstream timeout"}}]}""",
            "upstream timeout",
            null,
            new DTOOpenRouterError { Mensaje = "upstream timeout" });
        ResultadoOpenRouterCliente resultadoTextoNoJson = ResultadoOpenRouterCliente.Fallo(
            HttpStatusCode.OK,
            "{}",
            "texto no json que menciona context window",
            "OpenRouter devolvio JSON invalido.",
            "invalid_json",
            null);

        ResultadoIntencionContexto resultadoJson = adaptador.InterpretarDecision(
            CrearSolicitud(20, 20, null),
            resultadoCuerpoJson);
        ResultadoIntencionContexto resultadoTexto = adaptador.InterpretarDecision(
            CrearSolicitud(20, 20, null),
            resultadoTextoNoJson);

        Assert.Equal(AccionContextoTipo.Error, resultadoJson.TipoAccion);
        Assert.Equal(AccionContextoTipo.Error, resultadoTexto.TipoAccion);
    }

    [Fact]
    public void OpenCodeAdaptador_ErrorNoVentanaConTextoContextWindowEnCuerpo_NoDebeRetornarLimiteVentana()
    {
        OpenCodeAgenteAdaptador adaptador = new(
            new ConfiguracionIntencionOpenCode(PromptAgentePrueba, "mensajeria-contexto"),
            LectorMensajesSalientesPrueba.Crear());
        ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> resultadoCuerpoJson =
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Fallo(
                HttpStatusCode.InternalServerError,
                "{}",
                """{"name":"InternalError","data":{"message":"upstream down"},"echo":"context window"}""",
                "upstream down",
                "InternalError",
                new DTOOpenCodeError
                {
                    Nombre = "InternalError",
                    Datos = JsonSerializer.SerializeToElement(new { message = "upstream down" })
                });
        ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> resultadoTextoNoJson =
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Fallo(
                HttpStatusCode.OK,
                "{}",
                "no es json context window",
                "OpenCode devolvio JSON invalido.",
                "invalid_json",
                null);

        ResultadoIntencionContexto resultadoJson = adaptador.InterpretarDecision(
            CrearSolicitud(20, 20, null),
            resultadoCuerpoJson);
        ResultadoIntencionContexto resultadoTexto = adaptador.InterpretarDecision(
            CrearSolicitud(20, 20, null),
            resultadoTextoNoJson);

        Assert.Equal(AccionContextoTipo.Error, resultadoJson.TipoAccion);
        Assert.Equal(AccionContextoTipo.Error, resultadoTexto.TipoAccion);
    }

    [Fact]
    public async Task CacheVentanaAgenteOpenCode_FalloTransitorio_DebeAplicarTtlNegativoYRecuperarAlExpirar()
    {
        TimeProviderPrueba tiempo = new(new DateTimeOffset(2026, 7, 15, 10, 0, 0, TimeSpan.Zero));
        CacheVentanaAgenteOpenCode cache = CacheVentanaAgenteOpenCode.CrearConExpiracion(
            tiempo,
            TimeSpan.FromMinutes(30),
            TimeSpan.FromMinutes(1));
        int llamadas = 0;

        int? resultado1 = await cache.ObtenerLimiteVentanaTokensAsync(
            "ventas",
            _ =>
            {
                Interlocked.Increment(ref llamadas);
                return Task.FromResult<int?>(null);
            },
            CancellationToken.None);
        Assert.Null(resultado1);
        Assert.Equal(1, llamadas);

        int? resultado2 = await cache.ObtenerLimiteVentanaTokensAsync(
            "ventas",
            _ =>
            {
                Interlocked.Increment(ref llamadas);
                return Task.FromResult<int?>(null);
            },
            CancellationToken.None);
        Assert.Null(resultado2);
        Assert.Equal(1, llamadas);

        tiempo.Avanzar(TimeSpan.FromMinutes(2));

        int? resultado3 = await cache.ObtenerLimiteVentanaTokensAsync(
            "ventas",
            _ =>
            {
                Interlocked.Increment(ref llamadas);
                return Task.FromResult<int?>(200_000);
            },
            CancellationToken.None);
        Assert.Equal(200_000, resultado3);
        Assert.Equal(2, llamadas);

        int? resultado4 = await cache.ObtenerLimiteVentanaTokensAsync(
            "ventas",
            _ =>
            {
                Interlocked.Increment(ref llamadas);
                return Task.FromResult<int?>(200_000);
            },
            CancellationToken.None);
        Assert.Equal(200_000, resultado4);
        Assert.Equal(2, llamadas);
    }

    [Fact]
    public async Task CacheVentanaAgenteOpenCode_LlamadasConcurrentes_DebeInvocarResolverUnaSolaVez()
    {
        CacheVentanaAgenteOpenCode cache = new();
        TaskCompletionSource<bool> invocacionIniciada = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<int?> resolver = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        int invocaciones = 0;

        Task<int?>[] tareas = Enumerable.Range(0, 8)
            .Select(_ => cache.ObtenerLimiteVentanaTokensAsync(
                "ventas",
                async _ =>
                {
                    Interlocked.Increment(ref invocaciones);
                    invocacionIniciada.TrySetResult(true);
                    return await resolver.Task;
                },
                CancellationToken.None))
            .ToArray();

        await invocacionIniciada.Task.WaitAsync(TimeSpan.FromSeconds(3));
        resolver.TrySetResult(200_000);
        int?[] resultados = await Task.WhenAll(tareas);

        Assert.Equal(1, invocaciones);
        Assert.All(resultados, resultado => Assert.Equal(200_000, resultado));
    }

    [Fact]
    public async Task OpenCodeCliente_ObtenerAgentesYProveedoresHttpConFlotantesYDefault_DebeAutodescubrirSinFallar()
    {
        const string respuestaAgentes =
            """[{"name":"ventas","model":{"providerID":"anthropic","modelID":""}}]""";
        const string respuestaProveedores = """
            {
              "all": [
                {
                  "id": "proveedor-decimal",
                  "models": {
                    "modelo-decimal": { "limit": { "context": 200000.0 } }
                  }
                },
                {
                  "id": "proveedor-cientifico",
                  "models": {
                    "modelo-cientifico": { "limit": { "context": 1e6 } }
                  }
                },
                {
                  "id": "proveedor-overflow",
                  "models": {
                    "modelo-overflow": { "limit": { "context": 999999999999 } }
                  }
                },
                {
                  "id": "anthropic",
                  "models": {
                    "claude-sonnet": { "limit": { "context": 200000 } }
                  }
                }
              ],
              "default": { "anthropic": "claude-sonnet" }
            }
            """;
        ManejadorHttpOpenCodePrueba manejador = new(respuestaAgentes, respuestaProveedores);
        using HttpClient httpClient = new(manejador)
        {
            BaseAddress = new Uri("http://opencode.local/")
        };
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeCliente cliente = new(
            httpClient,
            new LoggerPrueba<OpenCodeCliente>(registroLogger));

        ResultadoOpenCodeCliente<DTOOpenCodeProveedoresInfo> resultadoProveedores =
            await cliente.ObtenerProveedoresAsync(CancellationToken.None);

        Assert.True(resultadoProveedores.Exitoso);

        ConfiguracionIntencionOpenCode configuracion = new(PromptAgentePrueba, "ventas")
        {
            Servidor = new Uri("http://opencode.local/")
        };
        OpenCodeAgenteAdaptador adaptador = new(
            configuracion,
            LectorMensajesSalientesPrueba.Crear());
        OpenCodeIntencionContextoServicio servicio = new(
            cliente,
            adaptador,
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(registroLogger),
            configuracion,
            new CacheVentanaAgenteOpenCode());

        ResultadoIntencionContexto resultado = await servicio.DecidirAsync(
            CrearSolicitudConMedicionPrevia(160_000),
            CancellationToken.None);

        Assert.Equal(AccionContextoTipo.LimiteVentanaAlcanzado, resultado.TipoAccion);
        Assert.Equal(
            DeteccionLimiteVentanaContextoTipo.Estimado,
            resultado.DeteccionLimiteVentana);
    }

    [Fact]
    public async Task OpenCodeIntencionContextoServicio_ProveedoresConListasNulas_DebeDegradarConWarningSinExcepcion()
    {
        ManejadorHttpOpenCodePrueba manejador = new(
            """[{"name":"ventas","model":{"providerID":"anthropic","modelID":""}}]""",
            """{"all": null, "default": null}""");
        using HttpClient httpClient = new(manejador)
        {
            BaseAddress = new Uri("http://opencode.local/")
        };
        RegistroLoggerPrueba registroLogger = new();
        OpenCodeCliente cliente = new(
            httpClient,
            new LoggerPrueba<OpenCodeCliente>(registroLogger));
        ConfiguracionIntencionOpenCode configuracion = new(PromptAgentePrueba, "ventas")
        {
            Servidor = new Uri("http://opencode.local/")
        };
        OpenCodeAgenteAdaptador adaptador = new(
            configuracion,
            LectorMensajesSalientesPrueba.Crear());
        OpenCodeIntencionContextoServicio servicio = new(
            cliente,
            adaptador,
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(registroLogger),
            configuracion,
            new CacheVentanaAgenteOpenCode());

        ResultadoIntencionContexto resultado = await servicio.DecidirAsync(
            CrearSolicitudConMedicionPrevia(160_000),
            CancellationToken.None);

        Assert.Equal(AccionContextoTipo.NoResponder, resultado.TipoAccion);
        Assert.Equal(1, manejador.LlamadasMensaje);
        Assert.Contains(
            registroLogger.Entradas,
            entrada => entrada.Nivel == LogLevel.Warning);
        registroLogger.AssertSinErrores();
    }

    private static SolicitudIntencionContexto CrearSolicitud(
        long idLineaConversacion,
        long idProcesamientoInternoMensaje,
        CompactacionContextoConversacion? compactacion,
        params MetadataEntradaContextoIA[] entradas)
    {
        return new SolicitudIntencionContexto
        {
            Solicitud = new SolicitudContextoConversacion
            {
                IDLineaConversacion = idLineaConversacion,
                IDProcesamientoInternoMensaje = idProcesamientoInternoMensaje,
                IDsProcesamientosInternosMensaje = [idProcesamientoInternoMensaje],
                FechaMensaje = new DateTime(2026, 7, 15, 10, 0, 0)
            },
            CompactacionContextoInicial = compactacion,
            MetadataEntradasContextoIA = entradas
        };
    }

    private static SolicitudIntencionContexto CrearSolicitudConMedicionPrevia(int totalTokens)
    {
        return CrearSolicitud(
            20,
            20,
            null,
            CrearEntrada(
                1,
                20,
                15,
                1,
                "decision_comando",
                "respuesta previa",
                new DateTime(2026, 7, 15, 10, 0, 0),
                new InformacionTecnicaLlamadaIAContexto { TotalTokens = totalTokens }),
            CrearEntrada(
                2,
                20,
                20,
                2,
                "mensaje_entrada",
                "hola",
                new DateTime(2026, 7, 15, 10, 1, 0)));
    }

    private static MetadataEntradaContextoIA CrearEntrada(
        long id,
        long idLineaConversacion,
        long? idProcesamientoInternoMensaje,
        int orden,
        string tipoEntrada,
        string? contenido,
        DateTime fechaCreacion,
        InformacionTecnicaLlamadaIAContexto? informacionTecnica = null)
    {
        return new MetadataEntradaContextoIA
        {
            ID = id,
            IDLineaConversacion = idLineaConversacion,
            IDProcesamientoInternoMensaje = idProcesamientoInternoMensaje,
            Orden = orden,
            IDRolContextoIA = tipoEntrada == "mensaje_entrada" ? "user" : "assistant",
            IDTipoEntradaContextoIA = tipoEntrada,
            Contenido = contenido,
            FechaEntrada = fechaCreacion,
            FechaCreacion = fechaCreacion,
            InformacionTecnicaLlamadaIA = informacionTecnica
        };
    }

    private sealed class TimeProviderPrueba : TimeProvider
    {
        private DateTimeOffset ahora;

        public TimeProviderPrueba(DateTimeOffset ahoraInicial)
        {
            ahora = ahoraInicial;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return ahora;
        }

        public void Avanzar(TimeSpan intervalo)
        {
            ahora = ahora.Add(intervalo);
        }
    }

    private sealed class ManejadorHttpOpenCodePrueba : HttpMessageHandler
    {
        private readonly string respuestaAgentes;
        private readonly string respuestaProveedores;

        public ManejadorHttpOpenCodePrueba(
            string respuestaAgentes,
            string respuestaProveedores)
        {
            this.respuestaAgentes = respuestaAgentes;
            this.respuestaProveedores = respuestaProveedores;
        }

        public int LlamadasMensaje { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string ruta = request.RequestUri!.AbsolutePath.Trim('/');
            HttpResponseMessage respuesta;

            if (request.Method == HttpMethod.Get && ruta == "agent")
            {
                respuesta = Crear(HttpStatusCode.OK, respuestaAgentes);
            }
            else if (request.Method == HttpMethod.Get && ruta == "provider")
            {
                respuesta = Crear(HttpStatusCode.OK, respuestaProveedores);
            }
            else if (request.Method == HttpMethod.Post && ruta == "session")
            {
                respuesta = Crear(
                    HttpStatusCode.OK,
                    """{"id":"sesion-1","title":"prueba"}""");
            }
            else if (request.Method == HttpMethod.Post
                && ruta.EndsWith("/message", StringComparison.Ordinal))
            {
                LlamadasMensaje++;
                respuesta = Crear(
                    HttpStatusCode.OK,
                    """
                    {
                      "info": {
                        "id": "msg-1",
                        "sessionID": "sesion-1",
                        "role": "assistant",
                        "providerID": "anthropic",
                        "modelID": "claude-sonnet",
                        "finish": "stop",
                        "tokens": { "input": 1, "output": 1, "reasoning": 0 }
                      },
                      "parts": [
                        {
                          "id": "parte-1",
                          "type": "text",
                          "text": "{\"accion\":\"no_responder\",\"motivo\":\"degradado\"}"
                        }
                      ]
                    }
                    """);
            }
            else if (request.Method == HttpMethod.Post
                && ruta.EndsWith("/abort", StringComparison.Ordinal))
            {
                respuesta = Crear(HttpStatusCode.OK, "true");
            }
            else if (request.Method == HttpMethod.Delete
                && ruta.StartsWith("session/", StringComparison.Ordinal))
            {
                respuesta = Crear(HttpStatusCode.OK, "true");
            }
            else
            {
                respuesta = Crear(HttpStatusCode.NotFound, "{}");
            }

            return Task.FromResult(respuesta);
        }

        private static HttpResponseMessage Crear(
            HttpStatusCode codigoEstado,
            string contenido)
        {
            return new HttpResponseMessage(codigoEstado)
            {
                Content = new StringContent(contenido, Encoding.UTF8, "application/json")
            };
        }
    }
}
