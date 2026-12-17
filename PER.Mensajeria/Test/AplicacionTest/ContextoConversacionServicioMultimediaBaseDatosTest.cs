using System.Text.Json;
using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Salida;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Aplicacion.OrquestarMensajeContexto;
using PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Entidad.Catalogos;
using PER.Mensajeria.Entidad.DAO;

namespace AplicacionTest;

public class ContextoConversacionServicioMultimediaBaseDatosTest
{
    private const string TipoEntradaResultadoValidacionSalida = "resultado_validacion_salida";

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task Responder_MultimediaValido_DebeRegistrarseConReferencia(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        UnitOfWorkFactoryPrueba unitOfWorkFactory = new(baseDatos);
        RegistrarContextoIAAplicacion registrar = new(unitOfWorkFactory);
        ConfiguracionMultimediaComando configuracion = new();
        IntencionContextoFake intencion = new(
            CrearDecisionComando(),
            CrearRespuestaMultimedia("SKU-1", "Mira esto"));
        ContextoConversacionServicio servicio = CrearServicio(
            intencion,
            new EjecucionComandoMultimediaFake(registrar),
            new CatalogoComandoFake("catalogo"),
            registrar,
            configuracion);
        RegistroLoggerPrueba registroLogger = new();

        ResultadoOrquestarMensajeContexto resultado = await CrearOrquestador(
            unitOfWorkFactory,
            servicio,
            registroLogger)
            .EjecutarAsync(procesamiento.ID, CancellationToken.None);

        Assert.Equal(ResultadoOrquestarMensajeContextoTipo.Procesado, resultado.Tipo);
        Assert.Equal(2, intencion.Llamadas.Count);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMetadataEntradaContextoIA entradaResultado = await contexto
            .MetadataEntradasContextoIA
            .AsNoTracking()
            .SingleAsync(entrada =>
                entrada.IDLineaConversacion == solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == "resultado_comando");
        Assert.DoesNotContain("catalogo/sku-1", entradaResultado.Contenido);
        Assert.DoesNotContain("catalogo", entradaResultado.Contenido);

        List<DAOElementoMultimediaContexto> elementosPersistidos = await contexto
            .ElementosMultimediaContexto
            .AsNoTracking()
            .Where(elemento => elemento.IDMetadataEntradaContextoIA == entradaResultado.ID)
            .ToListAsync();
        DAOElementoMultimediaContexto elementoPersistido = Assert.Single(elementosPersistidos);
        Assert.Equal("SKU-1", elementoPersistido.Identificador);
        Assert.Equal("catalogo", elementoPersistido.Proveedor);
        Assert.Equal("catalogo/sku-1", elementoPersistido.Clave);

        DAOMensaje salida = await contexto.Mensajes
            .AsNoTracking()
            .SingleAsync(mensajeActual =>
                mensajeActual.IDLineaConversacion == solicitud.IDLineaConversacion
                && mensajeActual.IDDireccionMensaje == "salida");
        Assert.Equal("imagen", salida.IDTipoMensaje);
        Assert.Equal("Ref. 123" + Environment.NewLine + "Mira esto", salida.Contenido);

        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje
            .AsNoTracking()
            .SingleAsync(archivoActual => archivoActual.IDMensaje == salida.ID);
        Assert.Equal("catalogo", archivo.ProveedorAlmacenamiento);
        Assert.Equal("catalogo/sku-1", archivo.UbicacionArchivo);
        Assert.Equal("image/jpeg", archivo.IDTipoContenidoArchivo);
        Assert.Equal($"{entradaResultado.ID}:SKU-1", archivo.IdentificadorExternoArchivo);
        Assert.DoesNotContain("http", archivo.UbicacionArchivo, StringComparison.OrdinalIgnoreCase);
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task Responder_MultimediaInvalido_DebeVolverALaIA(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        UnitOfWorkFactoryPrueba unitOfWorkFactory = new(baseDatos);
        RegistrarContextoIAAplicacion registrar = new(unitOfWorkFactory);
        await RegistrarResultadoComandoAsync(registrar, solicitud);
        IntencionContextoFake intencion = new(
            CrearRespuestaMultimedia("SKU-INESCRITO", "No existe"),
            CrearRespuestaMultimedia("SKU-1", "Ahora si"));
        ContextoConversacionServicio servicio = CrearServicio(
            intencion,
            new SinEjecucionComandosFake(),
            new CatalogoComandoFake(),
            registrar,
            new ConfiguracionMultimediaComando());
        RegistroLoggerPrueba registroLogger = new();

        ResultadoOrquestarMensajeContexto resultado = await CrearOrquestador(
            unitOfWorkFactory,
            servicio,
            registroLogger)
            .EjecutarAsync(procesamiento.ID, CancellationToken.None);

        Assert.Equal(ResultadoOrquestarMensajeContextoTipo.Procesado, resultado.Tipo);
        Assert.Equal(2, intencion.Llamadas.Count);
        Assert.Contains(
            intencion.Llamadas[1].MetadataEntradasContextoIA,
            entrada => entrada.IDTipoEntradaContextoIA == TipoEntradaResultadoValidacionSalida
                && entrada.Contenido is not null
                && entrada.Contenido.Contains(
                    "no existe en esta conversación",
                    StringComparison.Ordinal));

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOMetadataEntradaContextoIA> validaciones = await contexto
            .MetadataEntradasContextoIA
            .AsNoTracking()
            .Where(entrada =>
                entrada.IDLineaConversacion == solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == TipoEntradaResultadoValidacionSalida)
            .ToListAsync();
        Assert.Single(validaciones);

        DAOMensaje salida = await contexto.Mensajes
            .AsNoTracking()
            .SingleAsync(mensajeActual =>
                mensajeActual.IDLineaConversacion == solicitud.IDLineaConversacion
                && mensajeActual.IDDireccionMensaje == "salida");
        Assert.Equal("imagen", salida.IDTipoMensaje);
        Assert.Equal("Ref. 123" + Environment.NewLine + "Ahora si", salida.Contenido);
        registroLogger.AssertSinErrores();
    }

    private static async Task RegistrarResultadoComandoAsync(
        RegistrarContextoIAAplicacion registrar,
        SolicitudContextoConversacion solicitud)
    {
        ResultadoMultimediaComando resultado = CrearResultadoMultimedia();
        PlanProcesamientoResultadoComando plan = CrearPlanMultimedia(resultado);
        ResultadoRegistrarDecisionContextoIA decision = await registrar.RegistrarDecisionAsync(
            solicitud,
            CrearInformacionTecnica(AccionContextoTipo.Comando),
            new SolicitudRegistrarMetadataEntradaContextoIA
            {
                IDLineaConversacion = solicitud.IDLineaConversacion,
                IDMensaje = solicitud.IDMensaje,
                IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
                IDRolContextoIA = "assistant",
                IDTipoEntradaContextoIA = "decision_comando",
                Contenido = "{\"accion\":\"comando\",\"codigoComando\":\"catalogo\"}",
                FechaEntrada = DateTime.Now
            },
            new SolicitudPrepararEjecucionComandoContexto
            {
                ProveedorEjecucion = "fake",
                CodigoComando = "catalogo",
                ParametrosJson = "{}"
            },
            CancellationToken.None);

        await registrar.RegistrarMetadataResultadoComandoAsync(
            decision.EjecucionComando!.ID,
            new SolicitudRegistrarMetadataEntradaContextoIA
            {
                IDLineaConversacion = solicitud.IDLineaConversacion,
                IDMensaje = solicitud.IDMensaje,
                IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
                IDRolContextoIA = "tool",
                IDTipoEntradaContextoIA = TipoEntradaContextoIAConstante.ResultadoComando,
                Contenido = plan.ContenidoParaIA,
                FechaEntrada = DateTime.Now
            },
            Resultado<IResultadoComandoContexto>.Exito(resultado),
            plan,
            CancellationToken.None);
    }

    private static PlanProcesamientoResultadoComando CrearPlanMultimedia(
        ResultadoMultimediaComando resultado)
    {
        return new PlanProcesamientoResultadoComando
        {
            ContenidoParaIA = PresentacionResultadoComandoMultimedia.Formatear(resultado),
            ElementosMultimedia = resultado.Elementos
                .Select((elemento, indice) => new ElementoMultimediaContexto
                {
                    Orden = indice + 1,
                    Identificador = elemento.Identificador,
                    TipoMensaje = elemento.TipoContenido.TipoMensaje,
                    Mime = elemento.TipoContenido.Mime,
                    Extension = elemento.TipoContenido.Extension,
                    Proveedor = string.IsNullOrWhiteSpace(elemento.Referencia.Proveedor)
                        ? "catalogo"
                        : elemento.Referencia.Proveedor,
                    Clave = elemento.Referencia.Clave,
                    NombreArchivo = elemento.NombreArchivo,
                    TamanoBytes = elemento.TamanoBytes,
                    Pie = elemento.Pie,
                    VigenteHasta = resultado.VigenteHasta
                })
                .ToList()
        };
    }

    private static OrquestarMensajeContextoAplicacion CrearOrquestador(
        UnitOfWorkFactoryPrueba unitOfWorkFactory,
        ContextoConversacionServicio servicio,
        RegistroLoggerPrueba registroLogger)
    {
        return new OrquestarMensajeContextoAplicacion(
            unitOfWorkFactory,
            servicio,
            new SinPreparacionArchivosFake(),
            new RegistrarMensajeSalidaAplicacion(unitOfWorkFactory),
            new ColaEventosMensajeriaSalidaServicio(),
            new LoggerPrueba<OrquestarMensajeContextoAplicacion>(registroLogger));
    }

    private static ContextoConversacionServicio CrearServicio(
        IntencionContextoFake intencion,
        IEjecucionComandoContextoAplicacion ejecucion,
        IProveedorCatalogoComandoContextoServicio catalogo,
        RegistrarContextoIAAplicacion registrar,
        ConfiguracionMultimediaComando configuracion)
    {
        return new ContextoConversacionServicio(
            [],
            intencion,
            catalogo,
            ejecucion,
            new SinConsultaMensajesAnterioresFake(),
            registrar,
            RenderizadorMensajeContextoPrueba.Crear(),
            new SinCompactacionFake(),
            new ConfiguracionContextoConversacion { MaximoIteraciones = 3 },
            validadorSalidasContexto: new ValidadorSalidasContexto(
                configuracion,
                new RegistroProveedoresUrlMultimedia(),
                new TimeProviderInmediatoPrueba(
                    new DateTimeOffset(2026, 11, 5, 10, 0, 0, TimeSpan.Zero))));
    }

    private static ResultadoIntencionContexto CrearDecisionComando()
    {
        return ResultadoIntencionContexto.PedirComando(
            CrearInformacionTecnica(AccionContextoTipo.Comando),
            "{\"accion\":\"comando\",\"codigoComando\":\"catalogo\"}",
            "catalogo");
    }

    private static ResultadoIntencionContexto CrearRespuestaMultimedia(
        string identificador,
        string comentario)
    {
        return ResultadoIntencionContexto.Responder(
            CrearInformacionTecnica(AccionContextoTipo.Responder),
            JsonSerializer.Serialize(new
            {
                accion = "responder",
                mensajes = new[]
                {
                    new
                    {
                        tipoMensaje = "multimedia",
                        idMultimedia = identificador,
                        contenido = comentario
                    }
                }
            }),
            new MensajeSalienteContexto
            {
                TipoMensaje = "multimedia",
                IdentificadorMultimedia = identificador,
                ComentarioMultimedia = comentario,
                FechaMensaje = DateTime.Now
            });
    }

    private static ResultadoMultimediaComando CrearResultadoMultimedia()
    {
        return new ResultadoMultimediaComando
        {
            Texto = "Estos son los elementos disponibles.",
            VigenteHasta = new DateTimeOffset(2026, 11, 6, 10, 0, 0, TimeSpan.Zero),
            Elementos =
            [
                new ElementoMultimedia
                {
                    Identificador = "SKU-1",
                    TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                    Referencia = new ReferenciaMultimedia
                    {
                        Proveedor = "catalogo",
                        Clave = "catalogo/sku-1"
                    },
                    NombreArchivo = "sku-1.jpeg",
                    TamanoBytes = 123,
                    Pie = "Ref. 123"
                }
            ]
        };
    }

    private static SolicitudContextoConversacion CrearSolicitud(
        DAOMensaje mensaje,
        DAOProcesamientoInternoMensaje procesamiento)
    {
        return new SolicitudContextoConversacion
        {
            IDProcesamientoInternoMensaje = procesamiento.ID,
            IDsProcesamientosInternosMensaje = [procesamiento.ID],
            IDMensaje = mensaje.ID,
            IDConversacion = 1,
            IDLineaConversacion = mensaje.IDLineaConversacion,
            IDCuentaCanal = 1,
            TipoMensaje = mensaje.IDTipoMensaje,
            TelefonoOrigen = mensaje.TelefonoOrigen,
            TelefonoDestino = mensaje.TelefonoDestino,
            Contenido = mensaje.Contenido,
            IdentificadorExternoMensaje = mensaje.IdentificadorExternoMensaje,
            FechaMensaje = mensaje.FechaMensaje
        };
    }

    private static InformacionTecnicaLlamadaIAContexto CrearInformacionTecnica(
        AccionContextoTipo accion)
    {
        return new InformacionTecnicaLlamadaIAContexto
        {
            Proveedor = "fake",
            Modelo = "fake",
            Adaptador = "fake",
            AccionDecidida = accion.ToString(),
            Content = accion.ToString()
        };
    }

    private sealed class IntencionContextoFake : IIntencionContextoConversacionServicio
    {
        private readonly Queue<ResultadoIntencionContexto> resultados;

        public IntencionContextoFake(params ResultadoIntencionContexto[] resultados)
        {
            this.resultados = new Queue<ResultadoIntencionContexto>(resultados);
        }

        public List<SolicitudIntencionContexto> Llamadas { get; } = [];

        public Task<ResultadoIntencionContexto> DecidirAsync(
            SolicitudIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            Llamadas.Add(new SolicitudIntencionContexto
            {
                Solicitud = solicitud.Solicitud,
                Comandos = solicitud.Comandos.ToList(),
                DatosIntermedios = solicitud.DatosIntermedios.ToList(),
                MetadataEntradasContextoIA = solicitud.MetadataEntradasContextoIA.ToList(),
                CompactacionContextoInicial = solicitud.CompactacionContextoInicial,
                Iteracion = solicitud.Iteracion
            });

            return Task.FromResult(resultados.Dequeue());
        }

        public Task<ResultadoCompactacionIntencionContexto> CompactarAsync(
            SolicitudCompactacionIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class CatalogoComandoFake(params string[] codigos) :
        IProveedorCatalogoComandoContextoServicio
    {
        public Task<IReadOnlyList<ComandoContexto>> ObtenerAsync(
            SolicitudContextoConversacion solicitud,
            CancellationToken cancellationToken)
        {
            IReadOnlyList<ComandoContexto> comandos = codigos
                .Select(codigo => new ComandoContexto
                {
                    Codigo = codigo,
                    Descripcion = codigo,
                    Autorizado = true
                })
                .ToList();

            return Task.FromResult(comandos);
        }
    }

    private sealed class EjecucionComandoMultimediaFake(
        RegistrarContextoIAAplicacion registrar) :
        IEjecucionComandoContextoAplicacion
    {
        public string Proveedor => "fake";

        public Task<ResultadoEjecucionComandoContexto?> ReanudarActivaAsync(
            SolicitudContextoConversacion solicitud,
            IReadOnlyList<ComandoContexto> comandos,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<ResultadoEjecucionComandoContexto?>(null);
        }

        public async Task<ResultadoEjecucionComandoContexto> EjecutarAsync(
            SolicitudContextoConversacion solicitud,
            EjecucionComandoContexto ejecucion,
            ComandoContexto comando,
            IReadOnlyDictionary<string, string> parametros,
            CancellationToken cancellationToken)
        {
            ResultadoMultimediaComando resultado = CrearResultadoMultimedia();
            PlanProcesamientoResultadoComando plan = CrearPlanMultimedia(resultado);
            Resultado<IResultadoComandoContexto> resultadoComando = Resultado<IResultadoComandoContexto>.Exito(resultado);
            MetadataEntradaContextoIA entrada = await registrar.RegistrarMetadataResultadoComandoAsync(
                ejecucion.ID,
                new SolicitudRegistrarMetadataEntradaContextoIA
                {
                    IDLineaConversacion = solicitud.IDLineaConversacion,
                    IDMensaje = solicitud.IDMensaje,
                    IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
                    IDRolContextoIA = "tool",
                    IDTipoEntradaContextoIA = TipoEntradaContextoIAConstante.ResultadoComando,
                    Contenido = plan.ContenidoParaIA,
                    ToolCallID = ejecucion.ToolCallID,
                    FechaEntrada = DateTime.Now
                },
                resultadoComando,
                plan,
                cancellationToken);

            return new ResultadoEjecucionComandoContexto
            {
                Resultado = resultadoComando,
                MetadataEntradaResultado = entrada
            };
        }
    }

    private sealed class SinEjecucionComandosFake : IEjecucionComandoContextoAplicacion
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

    private sealed class SinConsultaMensajesAnterioresFake :
        IConsultaMensajesLineaConversacionAnteriorAplicacion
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

    private sealed class SinCompactacionFake : ICompactacionContextoConversacionAplicacion
    {
        public Task<CompactacionContextoConversacion?> ObtenerInicialAsync(
            long idLineaConversacion,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<CompactacionContextoConversacion?>(null);
        }
    }

    private sealed class SinPreparacionArchivosFake : IPrepararArchivosMensajeAplicacion
    {
        public Task EjecutarAsync(
            IReadOnlyList<MensajeEntranteContexto> mensajes,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
