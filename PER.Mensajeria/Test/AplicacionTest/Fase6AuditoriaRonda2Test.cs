using System.Net;
using System.Text.Json;
using AplicacionTest.Fakes;
using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.API.Canal;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Salida;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;
using PER.Mensajeria.Aplicacion.OrquestarMensajeContexto;
using PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO.IntencionOpenCode;

namespace AplicacionTest;

public class Fase6AuditoriaRonda2Test
{
    private const string PromptAgentePrueba =
        "Eres un agente de prueba especializado en pedidos.";

    [Fact]
    public async Task ContextoConversacionServicio_RechazoProveedorConCompactacionInicialSinTurnosPrevios_DebeFallarSinCompactar()
    {
        DateTime fechaTurno = new(2026, 7, 15, 10, 1, 0);
        CompactacionContextoConversacion compactacionInicial = new()
        {
            ID = 10,
            Version = 1,
            Contenido = "resumen previo",
            FechaCreacion = new DateTime(2026, 7, 15, 10, 0, 0)
        };
        MetadataEntradaContextoIA entradaTurnoActual = new()
        {
            ID = 1,
            IDLineaConversacion = 20,
            IDMensaje = 10,
            IDProcesamientoInternoMensaje = 1,
            Orden = 1,
            IDRolContextoIA = "user",
            IDTipoEntradaContextoIA = "mensaje_entrada",
            Contenido = "mensaje del turno",
            FechaEntrada = fechaTurno,
            FechaCreacion = fechaTurno
        };
        ResultadoIntencionContexto decision = ResultadoIntencionContexto.LimiteVentanaAlcanzado(
            CrearInformacionTecnica(),
            JsonSerializer.Serialize(new
            {
                accion = "limite_ventana",
                error = "context_length_exceeded"
            }),
            DeteccionLimiteVentanaContextoTipo.RechazoProveedor);
        IntencionContextoLimiteVentanaFake intencion = new(decision);
        ContextoConversacionServicio servicio = new(
            Array.Empty<IFiltroContextoConversacion>(),
            intencion,
            new ProveedorCatalogoComandoVacioFake(),
            new EjecucionComandoContextoAplicacionVaciaFake(),
            new ConsultaMensajesLineaAnteriorVaciaFake(),
            new RegistrarContextoIAFake(entradaTurnoActual),
            RenderizadorMensajeContextoPrueba.Crear(),
            new CompactacionContextoConversacionInicialFake(compactacionInicial),
            new ConfiguracionContextoConversacion { MaximoIteraciones = 5 });
        SolicitudContextoConversacion solicitud = new()
        {
            IDProcesamientoInternoMensaje = 1,
            IDsProcesamientosInternosMensaje = [1],
            IDMensaje = 10,
            IDConversacion = 30,
            IDLineaConversacion = 20,
            IDCuentaCanal = 5,
            TipoMensaje = "texto",
            TelefonoOrigen = "3000000001",
            TelefonoDestino = "3000000002",
            Contenido = "mensaje del turno",
            FechaMensaje = fechaTurno
        };

        ResultadoContextoConversacion resultado = await servicio.ResolverAsync(
            solicitud,
            CancellationToken.None);

        Assert.Equal(ResultadoContextoConversacionTipo.Error, resultado.TipoResultado);
        Assert.Contains("contexto anterior reducible", resultado.Error);
        Assert.Equal(0, intencion.LlamadasCompactar);
    }

    [Theory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task OrquestarMensajeContexto_MarcarErroresLoteAsync_DebeTransicionarEnProcesoAErrorEnBaseDatos(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje _, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        ResultadoCompactacionIntencionContexto compactacion =
            ResultadoCompactacionIntencionContexto.Exito(
                "snapshot",
                new InformacionTecnicaLlamadaIAContexto
                {
                    Proveedor = "fake",
                    Modelo = "fake",
                    Adaptador = "fake",
                    AccionDecidida = "Compactar"
                });
        FakeContextoConversacionServicio contextoConversacion =
            FakeContextoConversacionServicio.LimiteVentana(compactacion);
        RegistroLoggerPrueba registroLogger = new();
        IOrquestarMensajeContextoAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            contextoConversacion,
            registroLogger);

        ResultadoOrquestarMensajeContexto resultado = await aplicacion.EjecutarAsync(
            procesamiento.ID,
            CancellationToken.None);

        Assert.Equal(ResultadoOrquestarMensajeContextoTipo.RenovarLinea, resultado.Tipo);
        await using (MensajeriaContextoDB contexto = baseDatos.CrearContexto())
        {
            DAOProcesamientoInternoMensaje procesamientoEnProceso =
                await contexto.ProcesamientosInternosMensaje.SingleAsync(
                    procesamientoActual => procesamientoActual.ID == procesamiento.ID);
            Assert.Equal("en_proceso", procesamientoEnProceso.IDEstadoProcesamientoInternoMensaje);
        }

        await aplicacion.MarcarErroresLoteAsync(
            [procesamiento.ID],
            "Se alcanzo el limite maximo de renovaciones consecutivas (3) para el lote de contexto.",
            CancellationToken.None);

        await using (MensajeriaContextoDB contexto = baseDatos.CrearContexto())
        {
            DAOProcesamientoInternoMensaje procesamientoActualizado =
                await contexto.ProcesamientosInternosMensaje.SingleAsync(
                    procesamientoActual => procesamientoActual.ID == procesamiento.ID);
            Assert.Equal("error", procesamientoActualizado.IDEstadoProcesamientoInternoMensaje);
            Assert.Equal(1, procesamientoActualizado.Intentos);
            Assert.Contains("renovaciones consecutivas", procesamientoActualizado.Error);
        }
    }

    [Fact]
    public void OpenCodeAdaptador_JsonErrorNoEstandarEnHttp400_DebeDetectarLimiteVentanaDesdeDatosAdicionales()
    {
        DTOOpenCodeError errorOpenCode = JsonSerializer.Deserialize<DTOOpenCodeError>(
            """{"error":"context_length_exceeded"}""")!;
        OpenCodeAgenteAdaptador adaptador = new(
            new ConfiguracionIntencionOpenCode(PromptAgentePrueba, "mensajeria-contexto"),
            LectorMensajesSalientesPrueba.Crear());
        ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> resultadoCliente =
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Fallo(
                HttpStatusCode.BadRequest,
                "{}",
                """{"error":"context_length_exceeded"}""",
                "OpenCode devolvio HTTP 400.",
                null,
                errorOpenCode);

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            CrearSolicitudIntencion(),
            resultadoCliente);

        Assert.Equal(AccionContextoTipo.LimiteVentanaAlcanzado, resultado.TipoAccion);
        Assert.Equal(
            DeteccionLimiteVentanaContextoTipo.RechazoProveedor,
            resultado.DeteccionLimiteVentana);
    }

    [Fact]
    public void OpenRouterAdaptador_TextoPlanoEnHttp400_DebeDetectarLimiteVentana()
    {
        MiniMaxOpenRouterAdaptador adaptador = new(
            new ConfiguracionMiniMaxOpenRouter(PromptAgentePrueba),
            LectorMensajesSalientesPrueba.Crear());
        ResultadoOpenRouterCliente resultadoCliente = ResultadoOpenRouterCliente.Fallo(
            HttpStatusCode.BadRequest,
            "{}",
            "maximum context length exceeded",
            "OpenRouter devolvio JSON invalido.",
            "invalid_json",
            null);

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            CrearSolicitudIntencion(),
            resultadoCliente);

        Assert.Equal(AccionContextoTipo.LimiteVentanaAlcanzado, resultado.TipoAccion);
        Assert.Equal(
            DeteccionLimiteVentanaContextoTipo.RechazoProveedor,
            resultado.DeteccionLimiteVentana);
    }

    [Fact]
    public void OpenCodeIntencionContextoServicio_ConstructorConLimitesInvalidos_DebeLanzarArgumentOutOfRange()
    {
        ConfiguracionIntencionOpenCode configuracionCompactacionNegativa =
            new(PromptAgentePrueba, "mensajeria-contexto")
            {
                LimiteTokensCompactacion = -1
            };
        ConfiguracionIntencionOpenCode configuracionCompactacionMayorQueVentana =
            new(PromptAgentePrueba, "mensajeria-contexto")
            {
                LimiteVentanaTokens = 100,
                LimiteTokensCompactacion = 200
            };
        IOpenCodeCliente cliente = new OpenCodeClienteVacioFake();
        IOpenCodeAgenteAdaptador adaptador = new OpenCodeAgenteAdaptador(
            new ConfiguracionIntencionOpenCode(PromptAgentePrueba, "mensajeria-contexto"),
            LectorMensajesSalientesPrueba.Crear());
        ILogger<OpenCodeIntencionContextoServicio> logger =
            new LoggerPrueba<OpenCodeIntencionContextoServicio>(new RegistroLoggerPrueba());

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new OpenCodeIntencionContextoServicio(
                cliente,
                adaptador,
                logger,
                configuracionCompactacionNegativa));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new OpenCodeIntencionContextoServicio(
                cliente,
                adaptador,
                logger,
                configuracionCompactacionMayorQueVentana));
    }

    private static InformacionTecnicaLlamadaIAContexto CrearInformacionTecnica()
    {
        return new InformacionTecnicaLlamadaIAContexto
        {
            Proveedor = "fake",
            Modelo = "fake",
            Adaptador = "fake",
            AccionDecidida = nameof(AccionContextoTipo.LimiteVentanaAlcanzado),
            Content = "limite_ventana"
        };
    }

    private static SolicitudIntencionContexto CrearSolicitudIntencion()
    {
        return new SolicitudIntencionContexto
        {
            Solicitud = new SolicitudContextoConversacion
            {
                IDProcesamientoInternoMensaje = 1,
                IDsProcesamientosInternosMensaje = [1],
                IDMensaje = 10,
                IDConversacion = 30,
                IDLineaConversacion = 20,
                IDCuentaCanal = 5,
                TipoMensaje = "texto",
                TelefonoOrigen = "3000000001",
                TelefonoDestino = "3000000002",
                Contenido = "hola",
                FechaMensaje = new DateTime(2026, 7, 15, 10, 1, 0)
            },
            Iteracion = 1
        };
    }

    private static IOrquestarMensajeContextoAplicacion CrearAplicacion(
        BaseDatosPrueba baseDatos,
        IContextoConversacionServicio contextoConversacionServicio,
        RegistroLoggerPrueba registroLogger)
    {
        UnitOfWorkFactoryPrueba unitOfWorkFactory = new(baseDatos);
        return new OrquestarMensajeContextoAplicacion(
            unitOfWorkFactory,
            contextoConversacionServicio,
            new PrepararArchivosMensajeAplicacion(
                unitOfWorkFactory,
                Array.Empty<IObtencionArchivoCanal>(),
                Array.Empty<IAlmacenamientoArchivosMensajeria>(),
                new ConfiguracionPreparacionArchivos(),
                TimeProvider.System,
                new LoggerPrueba<PrepararArchivosMensajeAplicacion>(registroLogger)),
            new RegistrarMensajeSalidaAplicacion(unitOfWorkFactory),
            new ColaEventosMensajeriaSalidaServicio(),
            new LoggerPrueba<OrquestarMensajeContextoAplicacion>(registroLogger));
    }

    private sealed class IntencionContextoLimiteVentanaFake
        : IIntencionContextoConversacionServicio
    {
        private readonly ResultadoIntencionContexto decision;

        public IntencionContextoLimiteVentanaFake(ResultadoIntencionContexto decision)
        {
            this.decision = decision;
        }

        public int LlamadasCompactar { get; private set; }

        public Task<ResultadoIntencionContexto> DecidirAsync(
            SolicitudIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(decision);
        }

        public Task<ResultadoCompactacionIntencionContexto> CompactarAsync(
            SolicitudCompactacionIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            LlamadasCompactar++;
            return Task.FromResult(
                ResultadoCompactacionIntencionContexto.Exito(
                    "resumen nuevo",
                    CrearInformacionTecnica()));
        }
    }

    private sealed class ProveedorCatalogoComandoVacioFake
        : IProveedorCatalogoComandoContextoServicio
    {
        public Task<IReadOnlyList<ComandoContexto>> ObtenerAsync(
            SolicitudContextoConversacion solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<ComandoContexto>>([]);
        }
    }

    private sealed class EjecucionComandoContextoAplicacionVaciaFake
        : IEjecucionComandoContextoAplicacion
    {
        public string Proveedor => "fake";

        public Task<ResultadoEjecucionComandoContexto?> ReanudarActivaAsync(
            SolicitudContextoConversacion solicitud,
            IReadOnlyList<ComandoContexto> comandos,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<ResultadoEjecucionComandoContexto?>(null);
        }

        public Task<ResultadoEjecucionComandoContexto> EjecutarAsync(
            SolicitudContextoConversacion solicitud,
            EjecucionComandoContexto ejecucion,
            ComandoContexto comando,
            IReadOnlyDictionary<string, string> parametros,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class ConsultaMensajesLineaAnteriorVaciaFake
        : IConsultaMensajesLineaConversacionAnteriorAplicacion
    {
        public Task<IReadOnlyList<MetadataEntradaContextoIA>> ObtenerCicloAsync(
            long idConversacion,
            long idLineaConversacionActual,
            int ciclosHaciaAtras,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<MetadataEntradaContextoIA>>([]);
        }

        public Task<IReadOnlyList<MetadataEntradaContextoIA>> ObtenerCicloReferenciadoAsync(
            long idConversacion,
            long idLineaConversacionActual,
            long idLineaConversacionOrigen,
            long idProcesamientoInternoMensaje,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<MetadataEntradaContextoIA>>([]);
        }
    }

    private sealed class RegistrarContextoIAFake : IRegistrarContextoIAAplicacion
    {
        private readonly MetadataEntradaContextoIA metadataEntrada;

        public RegistrarContextoIAFake(MetadataEntradaContextoIA metadataEntrada)
        {
            this.metadataEntrada = metadataEntrada;
        }

        public Task<IReadOnlyList<MetadataEntradaContextoIA>> ObtenerMetadataEntradasAsync(
            long idLineaConversacion,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<MetadataEntradaContextoIA>>(
                [metadataEntrada]);
        }

        public Task<IReadOnlyList<MetadataEntradaContextoIA>> ObtenerMetadataEntradasProcesamientoAsync(
            long idLineaConversacion,
            long idProcesamientoInternoMensaje,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<MetadataEntradaContextoIA>>(
                [metadataEntrada]);
        }

        public Task<ResultadoRegistrarDecisionContextoIA> RegistrarDecisionAsync(
            SolicitudContextoConversacion solicitud,
            InformacionTecnicaLlamadaIAContexto informacionTecnicaLlamadaIA,
            SolicitudRegistrarMetadataEntradaContextoIA entrada,
            SolicitudPrepararEjecucionComandoContexto? preparacionEjecucion,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new ResultadoRegistrarDecisionContextoIA
            {
                MetadataEntradaDecision = new MetadataEntradaContextoIA
                {
                    ID = 100,
                    IDLineaConversacion = solicitud.IDLineaConversacion,
                    IDMensaje = solicitud.IDMensaje,
                    IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
                    Orden = 2,
                    IDRolContextoIA = "assistant",
                    IDTipoEntradaContextoIA = "limite_ventana",
                    Contenido = entrada.Contenido,
                    FechaEntrada = DateTime.Now,
                    FechaCreacion = DateTime.Now
                }
            });
        }

        public Task<MetadataEntradaContextoIA> RegistrarMetadataResultadoComandoAsync(
            long idEjecucionComandoContexto,
            SolicitudRegistrarMetadataEntradaContextoIA entrada,
            Resultado<IResultadoComandoContexto> resultadoComando,
            PlanProcesamientoResultadoComando? plan,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<MetadataEntradaContextoIA> RegistrarMetadataEntradaAsync(
            SolicitudRegistrarMetadataEntradaContextoIA solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new MetadataEntradaContextoIA
            {
                ID = 50,
                IDLineaConversacion = solicitud.IDLineaConversacion,
                IDMensaje = solicitud.IDMensaje,
                IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
                Orden = 1,
                IDRolContextoIA = solicitud.IDRolContextoIA,
                IDTipoEntradaContextoIA = solicitud.IDTipoEntradaContextoIA,
                Contenido = solicitud.Contenido,
                FechaEntrada = solicitud.FechaEntrada,
                FechaCreacion = DateTime.Now
            });
        }
    }

    private sealed class CompactacionContextoConversacionInicialFake
        : ICompactacionContextoConversacionAplicacion
    {
        private readonly CompactacionContextoConversacion? compactacionInicial;

        public CompactacionContextoConversacionInicialFake(
            CompactacionContextoConversacion? compactacionInicial)
        {
            this.compactacionInicial = compactacionInicial;
        }

        public Task<CompactacionContextoConversacion?> ObtenerInicialAsync(
            long idLineaConversacion,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(compactacionInicial);
        }
    }

    private sealed class OpenCodeClienteVacioFake : IOpenCodeCliente
    {
        public Task<ResultadoOpenCodeCliente<DTOOpenCodeSesion>> CrearSesionAsync(
            DTOOpenCodeCrearSesionSolicitud solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>> EnviarMensajeAsync(
            string idSesion,
            DTOOpenCodeMensajeSolicitud solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<ResultadoOpenCodeCliente<bool>> AbortarSesionAsync(
            string idSesion,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<ResultadoOpenCodeCliente<bool>> EliminarSesionAsync(
            string idSesion,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
