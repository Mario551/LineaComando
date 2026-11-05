using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using BuilderTest.Infraestructura;
using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PER.Comandos.LineaComandos.Builder;
using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;
using Xunit.Abstractions;
using static BuilderTest.Infraestructura.IntegracionCompletaMensajeriaLineaComandoEscenarioPrueba;
using static BuilderTest.Infraestructura.ValidacionFlujoCompletoMensajeriaPrueba;

namespace BuilderTest;

/// <summary>
/// Prueba con un modelo real de OpenRouter: el agente debe ofrecer opciones con
/// botones (o una lista) y el envio termina en el Infobip simulado. No se fija
/// cuantas llamadas hace el modelo ni en que orden: el tope de iteraciones es
/// el unico limite.
/// </summary>
public class IntegracionBotonesOpenRouteTest
{
    private const string ModeloOpenRoute = "minimax/minimax-m3";
    private const string Remitente = "573163432479";
    private const string MensajeUsuario =
        "Quiero agendar una cita, ¿qué días tienen disponibles?";
    private const string RutaBotones = "/whatsapp/1/message/interactive/buttons";
    private const string RutaLista = "/whatsapp/1/message/interactive/list";
    private const string TipoEntradaResultadoValidacionSalida =
        "resultado_validacion_salida";

    private static readonly TimeSpan TiempoEsperaFlujo = TimeSpan.FromMinutes(3);

    private readonly ITestOutputHelper output;

    public IntegracionBotonesOpenRouteTest(ITestOutputHelper output)
    {
        this.output = output;
    }

    public static IEnumerable<object[]> Motores
    {
        get
        {
            yield return [MotorIntegracionCompletaPrueba.PostgreSql];
            yield return [MotorIntegracionCompletaPrueba.SqlServer];
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task FlujoConModeloReal_DebeOfrecerOpcionesInteractivas(
        MotorIntegracionCompletaPrueba motor)
    {
        string? apiKey = Environment.GetEnvironmentVariable("OPENROUTE_MENSAJERIA");
        Skip.If(
            string.IsNullOrWhiteSpace(apiKey),
            "La variable OPENROUTE_MENSAJERIA no esta definida; la prueba real con OpenRouter se omite.");

        string promptAgente = CrearPromptAgenteBotones();
        string directorioOpenRouter = CrearDirectorioOpenRouterPrueba();
        output.WriteLine($"Archivos OpenRouter: {directorioOpenRouter}");
        await using ConfiguracionBaseDatosPrueba baseDatos =
            await CrearConfiguracionBaseDatosInfobipAsync(motor);
        RegistroLoggerPrueba registroLogger = new(output);
        HttpInfobipPrueba http = new(
            [$"infobip-modelo-real-{Guid.NewGuid():N}"]);
        ServiceCollection servicios = new();
        servicios.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddProvider(new LoggerProviderPrueba(registroLogger));
        });
        servicios.AddLineaComando(
            NombreFactoriaComando,
            (_, _, _) => Task.CompletedTask);
        LineaComandoBuilder lineaComandoBuilder = servicios.AddLineaComando();

        ConfigurarBaseDatos(lineaComandoBuilder, baseDatos);

        lineaComandoBuilder.AgregarMensajeria(builder => builder
            .ConfigurarLineaConversacion(TimeSpan.FromHours(24))
            .ConfigurarContextoConversacion(new ConfiguracionContextoConversacion
            {
                MaximoIteraciones = LimiteIteracionesPrueba
            })
            .ConfigurarContexto(contexto => contexto
                .UsarCatalogoComandos<CatalogoComandosLineaComandoPrueba>()
                .UsarIntencionOpenRouter(apiKey!, openRouter => openRouter.UsarMiniMax(
                    promptAgente,
                    minimax =>
                    {
                        minimax.MaximoTokens = 30000;
                        minimax.Temperatura = 0;
                    }))
                .UsarEjecutorLineaComando())
            .AgregarWorkerOrquestador()
            .AgregarWorkerMensajeriaInfobip(
                new Uri("https://api.infobip.test"),
                "api-key-prueba"));

        lineaComandoBuilder.Build();

        servicios
            .AddHttpClient<IInfobipWhatsAppCliente, InfobipWhatsAppCliente>()
            .ConfigurePrimaryHttpMessageHandler(() => http);

        await using ServiceProvider serviceProvider = servicios.BuildServiceProvider();
        await serviceProvider.InicializarLineaComandoAsync();
        await CrearCuentaCanalAsync(serviceProvider, baseDatos.CuentaCanal);
        List<IHostedService> hostedServices = serviceProvider
            .GetServices<IHostedService>()
            .ToList();
        using CancellationTokenSource timeoutFlujo = new(TiempoEsperaFlujo);
        long? idProcesamientoInternoMensaje = null;

        try
        {
            await IniciarHostedServicesAsync(hostedServices, timeoutFlujo.Token);

            string messageId = $"infobip-botones-real-{Guid.NewGuid():N}";
            IRecepcionWebhookInfobipAPI receptor = serviceProvider
                .GetRequiredService<IRecepcionWebhookInfobipAPI>();
            await receptor.RecibirAsync(
                CrearWebhookTexto(baseDatos.CuentaCanal, messageId, MensajeUsuario),
                timeoutFlujo.Token);
            DTORegistrarMensajeEntranteRespuesta respuestaEntrada =
                await EsperarRegistroEntradaAsync(
                    serviceProvider,
                    messageId,
                    timeoutFlujo.Token);
            idProcesamientoInternoMensaje =
                respuestaEntrada.IDProcesamientoInternoMensaje!.Value;

            ILogger<IntegracionBotonesOpenRouteTest> logger = serviceProvider
                .GetRequiredService<ILogger<IntegracionBotonesOpenRouteTest>>();
            logger.LogInformation(
                "Mensaje entrante registrado. IDProcesamientoInternoMensaje={IDProcesamientoInternoMensaje}, IDMensaje={IDMensaje}, IDConversacion={IDConversacion}, IDLineaConversacion={IDLineaConversacion}",
                respuestaEntrada.IDProcesamientoInternoMensaje,
                respuestaEntrada.IDMensaje,
                respuestaEntrada.IDConversacion,
                respuestaEntrada.IDLineaConversacion);

            ResultadoProcesamientoPrueba resultado =
                await EsperarProcesamientoTerminalAsync(
                    serviceProvider,
                    idProcesamientoInternoMensaje.Value,
                    timeoutFlujo.Token);
            await GuardarInformacionTecnicaOpenRouterAsync(
                directorioOpenRouter,
                resultado.InformacionTecnicaLlamadasIA,
                timeoutFlujo.Token);

            ValidarResultado(serviceProvider, resultado, http);
            registroLogger.AssertSinErrores();
        }
        catch (OperationCanceledException) when (timeoutFlujo.IsCancellationRequested)
        {
            await GuardarInformacionTecnicaDisponibleAsync(
                serviceProvider,
                directorioOpenRouter,
                idProcesamientoInternoMensaje);
            throw new TimeoutException(
                "El flujo con el modelo real supero el timeout de 3 minutos.");
        }
        catch
        {
            await GuardarInformacionTecnicaDisponibleAsync(
                serviceProvider,
                directorioOpenRouter,
                idProcesamientoInternoMensaje);
            throw;
        }
        finally
        {
            using CancellationTokenSource timeoutApagado =
                new(TimeSpan.FromSeconds(10));
            await DetenerHostedServicesAsync(
                hostedServices,
                timeoutApagado.Token);
        }
    }

    private static string CrearPromptAgenteBotones()
    {
        return "Eres el asistente de un consultorio odontologico. "
            + "Cuando el usuario deba elegir entre opciones (un dia, una hora, confirmar o rechazar algo), "
            + "DEBES responder SIEMPRE con un mensaje de tipo \"botones\" dentro de \"mensajes\". "
            + "No respondas solo con texto cuando exista una eleccion. "
            + "Usa entre 2 y 3 botones con titulos cortos, de maximo 20 caracteres, sin emojis ni markdown, e ids cortos y distintos. "
            + "Ejemplo de respuesta terminal valida: "
            + "{\"accion\":\"responder\",\"mensajes\":[{\"tipoMensaje\":\"botones\","
            + "\"contenido\":\"Estos son los dias disponibles. ¿Cual prefieres?\","
            + "\"botones\":[{\"id\":\"lunes\",\"titulo\":\"Lunes\"},"
            + "{\"id\":\"martes\",\"titulo\":\"Martes\"}]}]}. "
            + "Si el usuario pide una lista con mas de tres opciones puedes usar el tipo \"lista\". "
            + "No inventes comandos ni consultes herramientas si no es necesario. "
            + "Responde en espanol y no incluyas texto fuera del JSON.";
    }

    private static async Task<ConfiguracionBaseDatosPrueba>
        CrearConfiguracionBaseDatosInfobipAsync(
            MotorIntegracionCompletaPrueba motor)
    {
        EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
            motor == MotorIntegracionCompletaPrueba.PostgreSql
                ? MotorBaseDatosMigracion.PostgreSql
                : MotorBaseDatosMigracion.SqlServer,
            "botones_openrouter",
            incluirInfobip: true,
            incluirLineaComando: true);

        return new ConfiguracionBaseDatosPrueba(
            motor,
            esquema,
            $"cuenta_botones_openrouter_{Guid.NewGuid():N}");
    }

    private static async Task<ResultadoProcesamientoPrueba>
        EsperarProcesamientoTerminalAsync(
            IServiceProvider serviceProvider,
            long idProcesamientoInternoMensaje,
            CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            using IServiceScope alcance = serviceProvider.CreateScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DAOProcesamientoInternoMensaje procesamiento = await contexto
                .ProcesamientosInternosMensaje
                .AsNoTracking()
                .SingleAsync(
                    procesamientoActual => procesamientoActual.ID
                        == idProcesamientoInternoMensaje,
                    cancellationToken);

            if (procesamiento.IDEstadoProcesamientoInternoMensaje == "error")
            {
                throw new InvalidOperationException(
                    $"El procesamiento quedo en error: {procesamiento.Error}");
            }

            if (procesamiento.IDEstadoProcesamientoInternoMensaje == "procesado")
            {
                List<DAOMensaje> mensajesSalida = await contexto.Mensajes
                    .AsNoTracking()
                    .Where(mensaje => mensaje.IDDireccionMensaje == "salida")
                    .OrderBy(mensaje => mensaje.ID)
                    .ToListAsync(cancellationToken);
                List<DAOEnvioMensaje> envios = await contexto.EnviosMensaje
                    .AsNoTracking()
                    .OrderBy(envio => envio.ID)
                    .ToListAsync(cancellationToken);

                DAOEnvioMensaje? envioFallido = envios.FirstOrDefault(
                    envio => envio.IDEstadoEnvioMensaje == "fallido");
                if (envioFallido is not null)
                {
                    throw new InvalidOperationException(
                        $"El envio {envioFallido.ID} quedo fallido: {envioFallido.Error}");
                }

                bool enviosPendientes = envios.Any(envio =>
                    envio.IDEstadoEnvioMensaje is not "enviado" and not "fallido");
                if (enviosPendientes)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
                    continue;
                }

                List<DAOInformacionTecnicaLlamadaIALineaConversacion>
                    informacionTecnica = await contexto
                        .InformacionTecnicaLlamadasIALineaConversacion
                        .AsNoTracking()
                        .Where(registro =>
                            registro.IDProcesamientoInternoMensaje
                                == idProcesamientoInternoMensaje)
                        .OrderBy(registro => registro.Iteracion)
                        .ThenBy(registro => registro.ID)
                        .ToListAsync(cancellationToken);
                List<DAOMetadataEntradaContextoIA> metadata = await contexto
                    .MetadataEntradasContextoIA
                    .AsNoTracking()
                    .Where(entrada =>
                        entrada.IDProcesamientoInternoMensaje
                            == idProcesamientoInternoMensaje)
                    .OrderBy(entrada => entrada.Orden)
                    .ToListAsync(cancellationToken);

                return new ResultadoProcesamientoPrueba(
                    procesamiento,
                    mensajesSalida,
                    envios,
                    informacionTecnica,
                    metadata);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
        }

        throw new OperationCanceledException(cancellationToken);
    }

    private static void ValidarResultado(
        IServiceProvider serviceProvider,
        ResultadoProcesamientoPrueba resultado,
        HttpInfobipPrueba http)
    {
        Assert.Equal(
            "procesado",
            resultado.Procesamiento.IDEstadoProcesamientoInternoMensaje);
        Assert.NotNull(resultado.Procesamiento.FechaProcesado);
        Assert.Null(resultado.Procesamiento.Error);
        Assert.InRange(
            resultado.InformacionTecnicaLlamadasIA.Count,
            1,
            LimiteIteracionesPrueba);
        Assert.All(
            resultado.InformacionTecnicaLlamadasIA,
            llamada =>
            {
                Assert.Equal(ModeloOpenRoute, llamada.Modelo);
                Assert.Equal(
                    nameof(MiniMaxOpenRouterAdaptador),
                    llamada.Adaptador);
            });

        // El modelo no debe terminar por el tope de iteraciones: la ultima
        // llamada registrada tiene que ser una respuesta terminal.
        Assert.Equal(
            nameof(AccionContextoTipo.Responder),
            resultado.InformacionTecnicaLlamadasIA[^1].AccionDecidida);

        List<DAOMensaje> interactivos = resultado.MensajesSalida
            .Where(mensaje => mensaje.IDTipoMensaje is "botones" or "lista")
            .ToList();
        Assert.True(
            interactivos.Count > 0,
            "El modelo debe ofrecer opciones con un mensaje de tipo botones o lista.");

        List<PeticionHttpInfobipPrueba> peticionesInteractivas = http.Peticiones
            .Where(peticion => peticion.Ruta is RutaBotones or RutaLista)
            .ToList();
        Assert.True(
            peticionesInteractivas.Count > 0,
            "El Infobip simulado debe recibir al menos una peticion interactiva.");

        foreach (PeticionHttpInfobipPrueba peticion in peticionesInteractivas)
        {
            using JsonDocument documento = JsonDocument.Parse(peticion.Cuerpo);
            JsonElement contenido = documento.RootElement.GetProperty("content");
            if (peticion.Ruta == RutaBotones)
            {
                ValidarBotonesInfobip(contenido);
            }
            else
            {
                ValidarListaInfobip(contenido);
            }
        }

        using IServiceScope alcance = serviceProvider.CreateScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        foreach (DAOMensaje mensaje in interactivos)
        {
            List<DAOOpcionMensaje> opciones = contexto.OpcionesMensaje
                .AsNoTracking()
                .Where(opcion => opcion.IDMensaje == mensaje.ID)
                .OrderBy(opcion => opcion.Orden)
                .ToList();

            Assert.NotEmpty(opciones);
            Assert.All(
                opciones,
                opcion =>
                {
                    Assert.False(string.IsNullOrWhiteSpace(opcion.Identificador));
                    Assert.False(string.IsNullOrWhiteSpace(opcion.Titulo));
                });
            Assert.Equal(
                opciones.Count,
                opciones.Select(opcion => opcion.Identificador)
                    .Distinct(StringComparer.Ordinal)
                    .Count());

            if (mensaje.IDTipoMensaje == "botones")
            {
                Assert.InRange(opciones.Count, 1, 3);
                Assert.All(
                    opciones,
                    opcion => Assert.InRange(opcion.Titulo.Length, 1, 20));
            }
            else
            {
                Assert.InRange(opciones.Count, 1, 10);
                Assert.All(
                    opciones,
                    opcion => Assert.InRange(opcion.Titulo.Length, 1, 24));
            }
        }

        // Si el modelo recibio correcciones de validacion, el resultado procesado
        // con salidas validas demuestra que termino corrigiendo.
        List<DAOMetadataEntradaContextoIA> validaciones =
            resultado.MetadataEntradasContextoIA
                .Where(entrada => entrada.IDTipoEntradaContextoIA
                    == TipoEntradaResultadoValidacionSalida)
                .ToList();
        Assert.All(
            validaciones,
            validacion => Assert.False(
                string.IsNullOrWhiteSpace(validacion.Contenido)));
    }

    private static void ValidarBotonesInfobip(JsonElement contenido)
    {
        JsonElement botones = contenido
            .GetProperty("action")
            .GetProperty("buttons");
        int cantidad = botones.GetArrayLength();
        Assert.InRange(cantidad, 1, 3);

        HashSet<string> identificadores = new(StringComparer.Ordinal);
        HashSet<string> titulos = new(StringComparer.Ordinal);
        foreach (JsonElement boton in botones.EnumerateArray())
        {
            Assert.Equal("REPLY", boton.GetProperty("type").GetString());
            string id = boton.GetProperty("id").GetString() ?? string.Empty;
            string titulo = boton.GetProperty("title").GetString() ?? string.Empty;

            Assert.False(string.IsNullOrWhiteSpace(id));
            Assert.InRange(titulo.Length, 1, 20);
            Assert.True(identificadores.Add(id), $"El id '{id}' esta repetido.");
            Assert.True(titulos.Add(titulo), $"El titulo '{titulo}' esta repetido.");
        }
    }

    private static void ValidarListaInfobip(JsonElement contenido)
    {
        JsonElement accion = contenido.GetProperty("action");
        string textoBoton = accion.GetProperty("title").GetString() ?? string.Empty;
        Assert.InRange(textoBoton.Length, 1, 20);

        JsonElement secciones = accion.GetProperty("sections");
        int cantidadSecciones = secciones.GetArrayLength();
        Assert.InRange(cantidadSecciones, 1, 10);

        int totalFilas = 0;
        HashSet<string> identificadores = new(StringComparer.Ordinal);
        foreach (JsonElement seccion in secciones.EnumerateArray())
        {
            JsonElement filas = seccion.GetProperty("rows");
            Assert.True(filas.GetArrayLength() > 0);

            foreach (JsonElement fila in filas.EnumerateArray())
            {
                totalFilas++;
                string id = fila.GetProperty("id").GetString() ?? string.Empty;
                string titulo = fila.GetProperty("title").GetString() ?? string.Empty;
                Assert.False(string.IsNullOrWhiteSpace(id));
                Assert.InRange(titulo.Length, 1, 24);
                Assert.True(identificadores.Add(id), $"El id '{id}' esta repetido.");

                if (fila.TryGetProperty("description", out JsonElement descripcion)
                    && descripcion.ValueKind == JsonValueKind.String)
                {
                    Assert.InRange(descripcion.GetString()!.Length, 0, 72);
                }
            }
        }

        Assert.InRange(totalFilas, 1, 10);
    }

    private static string CrearDirectorioOpenRouterPrueba()
    {
        // Formato: /tmp/per_mensajeria_openrouter_yyyyMMddHHmmss_{Guid}
        string fecha = DateTime.Now.ToString(
            "yyyyMMddHHmmss",
            CultureInfo.InvariantCulture);
        string ruta = Path.Combine(
            Path.GetTempPath(),
            $"per_mensajeria_openrouter_{fecha}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(ruta);
        return ruta;
    }

    private static async Task GuardarInformacionTecnicaDisponibleAsync(
        IServiceProvider serviceProvider,
        string directorio,
        long? idProcesamientoInternoMensaje)
    {
        if (idProcesamientoInternoMensaje is null)
        {
            return;
        }

        try
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            using IServiceScope alcance = serviceProvider.CreateScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            List<DAOInformacionTecnicaLlamadaIALineaConversacion> metadata =
                await contexto
                    .InformacionTecnicaLlamadasIALineaConversacion
                    .AsNoTracking()
                    .Where(registro =>
                        registro.IDProcesamientoInternoMensaje
                            == idProcesamientoInternoMensaje.Value)
                    .OrderBy(registro => registro.Iteracion)
                    .ThenBy(registro => registro.ID)
                    .ToListAsync(timeout.Token);
            await GuardarInformacionTecnicaOpenRouterAsync(
                directorio,
                metadata,
                timeout.Token);
        }
        catch (Exception excepcion)
        {
            File.WriteAllText(
                Path.Combine(directorio, "error_guardando_artefactos.txt"),
                excepcion.ToString());
        }
    }

    private static async Task GuardarInformacionTecnicaOpenRouterAsync(
        string directorio,
        IReadOnlyList<DAOInformacionTecnicaLlamadaIALineaConversacion> metadata,
        CancellationToken cancellationToken)
    {
        JsonSerializerOptions opciones = new() { WriteIndented = true };
        string metadataJson = JsonSerializer.Serialize(metadata, opciones);
        await File.WriteAllTextAsync(
            Path.Combine(directorio, "metadata_openrouter.json"),
            metadataJson,
            Encoding.UTF8,
            cancellationToken);

        foreach (DAOInformacionTecnicaLlamadaIALineaConversacion registro in metadata)
        {
            string prefijo = Path.Combine(
                directorio,
                $"iteracion_{registro.Iteracion}");
            await File.WriteAllTextAsync(
                $"{prefijo}_request.json",
                FormatearJson(registro.RequestJson),
                Encoding.UTF8,
                cancellationToken);
            await File.WriteAllTextAsync(
                $"{prefijo}_response.json",
                FormatearJson(registro.ResponseJson),
                Encoding.UTF8,
                cancellationToken);
            await File.WriteAllTextAsync(
                $"{prefijo}_content.txt",
                registro.Content ?? string.Empty,
                Encoding.UTF8,
                cancellationToken);
            await File.WriteAllTextAsync(
                $"{prefijo}_reasoning.txt",
                registro.Reasoning ?? string.Empty,
                Encoding.UTF8,
                cancellationToken);
            await File.WriteAllTextAsync(
                $"{prefijo}_reasoning_details.json",
                FormatearJson(registro.ReasoningDetailsJson),
                Encoding.UTF8,
                cancellationToken);
            await File.WriteAllTextAsync(
                $"{prefijo}_metadata.json",
                JsonSerializer.Serialize(registro, opciones),
                Encoding.UTF8,
                cancellationToken);
        }
    }

    private static string FormatearJson(string? contenido)
    {
        if (string.IsNullOrWhiteSpace(contenido))
        {
            return contenido ?? string.Empty;
        }

        try
        {
            using JsonDocument documento = JsonDocument.Parse(contenido);
            return JsonSerializer.Serialize(
                documento.RootElement,
                new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException)
        {
            return contenido;
        }
    }

    private static DTOInfobipWebhook CrearWebhookTexto(
        string cuenta,
        string messageId,
        string texto)
    {
        return new DTOInfobipWebhook
        {
            MessageCount = 1,
            PendingMessageCount = 0,
            Results =
            [
                new DTOInfobipResult
                {
                    From = Remitente,
                    To = cuenta,
                    IntegrationType = "WHATSAPP",
                    ReceivedAt = "2026-08-07T12:00:00.000+0000",
                    MessageId = messageId,
                    Message = new DTOInfobipMessage
                    {
                        Type = "TEXT",
                        Text = texto
                    },
                    Contact = new DTOInfobipContactProfile
                    {
                        Name = "Mario",
                        PhoneNumber = Remitente,
                        UserId = "CO.1776622120445919"
                    },
                    Price = new DTOInfobipMessagePrice
                    {
                        PricePerMessage = 0,
                        Currency = "USD"
                    }
                }
            ]
        };
    }

    private sealed record ResultadoProcesamientoPrueba(
        DAOProcesamientoInternoMensaje Procesamiento,
        List<DAOMensaje> MensajesSalida,
        List<DAOEnvioMensaje> Envios,
        List<DAOInformacionTecnicaLlamadaIALineaConversacion>
            InformacionTecnicaLlamadasIA,
        List<DAOMetadataEntradaContextoIA> MetadataEntradasContextoIA);

    private sealed class HttpInfobipPrueba : HttpMessageHandler
    {
        private readonly object candado = new();
        private readonly List<PeticionHttpInfobipPrueba> peticiones = [];
        private readonly Queue<string> identificadores;

        public HttpInfobipPrueba(IEnumerable<string> identificadores)
        {
            this.identificadores = new Queue<string>(identificadores);
        }

        public IReadOnlyList<PeticionHttpInfobipPrueba> Peticiones
        {
            get
            {
                lock (candado)
                {
                    return peticiones.ToList();
                }
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string cuerpo = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            string messageId;
            lock (candado)
            {
                messageId = identificadores.Count > 0
                    ? identificadores.Dequeue()
                    : $"infobip-{Guid.NewGuid():N}";
                peticiones.Add(new PeticionHttpInfobipPrueba(
                    request.RequestUri?.AbsolutePath ?? string.Empty,
                    cuerpo));
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$$"""
                    {
                      "to": "573163432479",
                      "messageCount": 1,
                      "messageId": "{{{messageId}}}",
                      "status": {
                        "groupId": 1,
                        "groupName": "PENDING",
                        "id": 7,
                        "name": "PENDING_ENROUTE",
                        "description": "Message sent to next instance"
                      }
                    }
                    """,
                    Encoding.UTF8,
                    "application/json")
            };
        }
    }

    private sealed record PeticionHttpInfobipPrueba(string Ruta, string Cuerpo);
}
