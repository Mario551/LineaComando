using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.API.Canal;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Salida;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.OrquestarMensajeContexto;
using PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Entidad.DAO;

namespace AplicacionTest;

public class ContextoConversacionServicioSalidaInvalidaBaseDatosTest
{
    private const string TipoEntradaResultadoValidacionSalida = "resultado_validacion_salida";

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task SalidaInvalida_DebeRegistrarErrorYContinuarCiclo(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        IntencionContextoFake intencion = new(
            CrearSalidaInvalida(
                "Se requieren entre 1 y 3 botones; se recibieron 4."),
            CrearRespuestaValida());
        ContextoConversacionServicio servicio = CrearServicio(
            baseDatos,
            intencion,
            maximoIteraciones: 3);

        ResultadoContextoConversacion resultado = await servicio.ResolverAsync(
            solicitud,
            CancellationToken.None);

        Assert.Equal(ResultadoContextoConversacionTipo.ConSalidas, resultado.TipoResultado);
        Assert.Equal("respuesta valida", Assert.Single(resultado.MensajesSalientes).Contenido);
        Assert.Equal(2, intencion.Llamadas.Count);

        SolicitudIntencionContexto segundaLlamada = intencion.Llamadas[1];
        MetadataEntradaContextoIA entradaValidacion = Assert.Single(
            segundaLlamada.MetadataEntradasContextoIA,
            entrada => entrada.IDTipoEntradaContextoIA == TipoEntradaResultadoValidacionSalida);
        Assert.Equal("user", entradaValidacion.IDRolContextoIA);
        Assert.Contains("no cumple el protocolo", entradaValidacion.Contenido);
        Assert.Contains("Se requieren entre 1 y 3 botones", entradaValidacion.Contenido);
        Assert.Contains(
            segundaLlamada.MetadataEntradasContextoIA,
            entrada => entrada.IDTipoEntradaContextoIA == "respuesta_final");

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOMetadataEntradaContextoIA> validaciones = await contexto
            .MetadataEntradasContextoIA
            .AsNoTracking()
            .Where(entrada =>
                entrada.IDLineaConversacion == solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == TipoEntradaResultadoValidacionSalida)
            .OrderBy(entrada => entrada.Orden)
            .ToListAsync();

        DAOMetadataEntradaContextoIA validacionPersistida = Assert.Single(validaciones);
        Assert.Equal("user", validacionPersistida.IDRolContextoIA);
        Assert.Contains("no cumple el protocolo", validacionPersistida.Contenido);
        Assert.Contains("Se requieren entre 1 y 3 botones", validacionPersistida.Contenido);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task SalidaInvalida_AgotaIteraciones_DebeTerminarEnLimite(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        IntencionContextoFake intencion = IntencionContextoFake.Siempre(
            _ => CrearSalidaInvalida(
                "Se requieren entre 1 y 3 botones; se recibieron 4."));
        ContextoConversacionServicio servicio = CrearServicio(
            baseDatos,
            intencion,
            maximoIteraciones: 3);

        ResultadoContextoConversacion resultado = await servicio.ResolverAsync(
            solicitud,
            CancellationToken.None);

        Assert.Equal(ResultadoContextoConversacionTipo.LimiteIteracionesAlcanzado, resultado.TipoResultado);
        Assert.Equal(3, resultado.IteracionesRealizadas);
        Assert.Equal(3, resultado.MaximoIteraciones);
        Assert.Equal(3, intencion.Llamadas.Count);
        Assert.Empty(resultado.MensajesSalientes);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOMetadataEntradaContextoIA> validaciones = await contexto
            .MetadataEntradasContextoIA
            .AsNoTracking()
            .Where(entrada =>
                entrada.IDLineaConversacion == solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == TipoEntradaResultadoValidacionSalida)
            .ToListAsync();

        Assert.Equal(3, validaciones.Count);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RespuestaVacia_DebeVolverAPedirYEnviar(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        IntencionContextoFake intencion = new(
            CrearRespuestaVacia(),
            CrearRespuestaValida());
        ContextoConversacionServicio servicio = CrearServicio(
            baseDatos,
            intencion,
            maximoIteraciones: 3);
        UnitOfWorkFactoryPrueba unitOfWorkFactory = new(baseDatos);
        RegistroLoggerPrueba registroLogger = new();
        OrquestarMensajeContextoAplicacion orquestador = new(
            unitOfWorkFactory,
            servicio,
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

        ResultadoOrquestarMensajeContexto resultado = await orquestador.EjecutarAsync(
            procesamiento.ID,
            CancellationToken.None);

        Assert.Equal(ResultadoOrquestarMensajeContextoTipo.Procesado, resultado.Tipo);
        Assert.Equal(2, intencion.Llamadas.Count);

        SolicitudIntencionContexto segundaLlamada = intencion.Llamadas[1];
        Assert.Contains(
            segundaLlamada.MetadataEntradasContextoIA,
            entrada => entrada.IDTipoEntradaContextoIA == TipoEntradaResultadoValidacionSalida
                && entrada.Contenido is not null
                && entrada.Contenido.Contains("La respuesta llegó vacía", StringComparison.Ordinal));
        Assert.Contains(
            segundaLlamada.MetadataEntradasContextoIA,
            entrada => entrada.IDRolContextoIA == "assistant"
                && entrada.IDTipoEntradaContextoIA == "respuesta_final"
                && !string.IsNullOrWhiteSpace(entrada.Contenido));

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOProcesamientoInternoMensaje procesamientoActualizado =
            await contexto.ProcesamientosInternosMensaje
                .SingleAsync(procesamientoActual => procesamientoActual.ID == procesamiento.ID);
        List<DAOMetadataEntradaContextoIA> validaciones = await contexto
            .MetadataEntradasContextoIA
            .AsNoTracking()
            .Where(entrada =>
                entrada.IDLineaConversacion == solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == TipoEntradaResultadoValidacionSalida)
            .ToListAsync();
        List<DAOMetadataEntradaContextoIA> respuestasFinales = await contexto
            .MetadataEntradasContextoIA
            .AsNoTracking()
            .Where(entrada =>
                entrada.IDLineaConversacion == solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == "respuesta_final")
            .OrderBy(entrada => entrada.Orden)
            .ToListAsync();

        Assert.Equal("procesado", procesamientoActualizado.IDEstadoProcesamientoInternoMensaje);
        Assert.NotNull(procesamientoActualizado.FechaProcesado);
        Assert.Single(validaciones);
        Assert.Equal(2, respuestasFinales.Count);
        Assert.Contains(
            respuestasFinales,
            entrada => entrada.Contenido is not null
                && entrada.Contenido.Contains("respuesta valida", StringComparison.Ordinal));
        Assert.All(
            respuestasFinales,
            entrada => Assert.False(string.IsNullOrWhiteSpace(entrada.Contenido)));
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RespuestaVacia_Siempre_DebeTerminarEnLimite(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        IntencionContextoFake intencion = IntencionContextoFake.Siempre(
            _ => CrearRespuestaVacia());
        ContextoConversacionServicio servicio = CrearServicio(
            baseDatos,
            intencion,
            maximoIteraciones: 3);

        ResultadoContextoConversacion resultado = await servicio.ResolverAsync(
            solicitud,
            CancellationToken.None);

        Assert.Equal(ResultadoContextoConversacionTipo.LimiteIteracionesAlcanzado, resultado.TipoResultado);
        Assert.Equal(3, resultado.IteracionesRealizadas);
        Assert.Equal(3, resultado.MaximoIteraciones);
        Assert.Equal(3, intencion.Llamadas.Count);
        Assert.Empty(resultado.MensajesSalientes);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOMetadataEntradaContextoIA> validaciones = await contexto
            .MetadataEntradasContextoIA
            .AsNoTracking()
            .Where(entrada =>
                entrada.IDLineaConversacion == solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == TipoEntradaResultadoValidacionSalida)
            .ToListAsync();

        Assert.Equal(3, validaciones.Count);
        Assert.All(
            validaciones,
            validacion => Assert.Contains("La respuesta llegó vacía", validacion.Contenido));
    }

    private static ContextoConversacionServicio CrearServicio(
        BaseDatosPrueba baseDatos,
        IntencionContextoFake intencion,
        int maximoIteraciones)
    {
        RegistrarContextoIAAplicacion registrar = new(new UnitOfWorkFactoryPrueba(baseDatos));

        return new ContextoConversacionServicio(
            [],
            intencion,
            new SinCatalogoComandosFake(),
            new SinEjecucionComandosFake(),
            new SinConsultaMensajesAnterioresFake(),
            registrar,
            RenderizadorMensajeContextoPrueba.Crear(),
            new SinCompactacionFake(),
            new ConfiguracionContextoConversacion
            {
                MaximoIteraciones = maximoIteraciones
            });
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

    private static ResultadoIntencionContexto CrearRespuestaVacia()
    {
        const string error = "La respuesta llegó vacía. Responde con una acción válida en JSON (responder, no_responder o una herramienta).";
        return ResultadoIntencionContexto.SalidaInvalida(
            CrearInformacionTecnica(AccionContextoTipo.SalidaInvalida),
            "(respuesta vacía)",
            [error]);
    }

    private static ResultadoIntencionContexto CrearSalidaInvalida(string error)
    {
        return ResultadoIntencionContexto.SalidaInvalida(
            CrearInformacionTecnica(AccionContextoTipo.SalidaInvalida),
            CrearRespuestaCuatroBotones(),
            [error]);
    }

    private static ResultadoIntencionContexto CrearRespuestaValida()
    {
        return ResultadoIntencionContexto.Responder(
            CrearInformacionTecnica(AccionContextoTipo.Responder),
            "{\"accion\":\"responder\",\"mensajes\":[{\"tipoMensaje\":\"texto\",\"contenido\":\"respuesta valida\"}]}",
            new MensajeSalienteContexto
            {
                TipoMensaje = "texto",
                Contenido = "respuesta valida",
                FechaMensaje = DateTime.Now
            });
    }

    private static string CrearRespuestaCuatroBotones()
    {
        return "{\"accion\":\"responder\",\"mensajes\":[{\"tipoMensaje\":\"botones\","
            + "\"contenido\":\"Elige una opcion\",\"botones\":["
            + "{\"id\":\"uno\",\"titulo\":\"Uno\"},"
            + "{\"id\":\"dos\",\"titulo\":\"Dos\"},"
            + "{\"id\":\"tres\",\"titulo\":\"Tres\"},"
            + "{\"id\":\"cuatro\",\"titulo\":\"Cuatro\"}]}]}";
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
        private readonly Func<int, ResultadoIntencionContexto>? generador;

        public IntencionContextoFake(params ResultadoIntencionContexto[] resultados)
        {
            this.resultados = new Queue<ResultadoIntencionContexto>(resultados);
        }

        private IntencionContextoFake(Func<int, ResultadoIntencionContexto> generador)
        {
            this.generador = generador;
            resultados = new Queue<ResultadoIntencionContexto>();
        }

        public List<SolicitudIntencionContexto> Llamadas { get; } = [];

        public static IntencionContextoFake Siempre(
            Func<int, ResultadoIntencionContexto> generador)
        {
            return new IntencionContextoFake(generador);
        }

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

            ResultadoIntencionContexto resultado = generador is not null
                ? generador(Llamadas.Count)
                : resultados.Dequeue();
            return Task.FromResult(resultado);
        }

        public Task<ResultadoCompactacionIntencionContexto> CompactarAsync(
            SolicitudCompactacionIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class SinCatalogoComandosFake : IProveedorCatalogoComandoContextoServicio
    {
        public Task<IReadOnlyList<ComandoContexto>> ObtenerAsync(
            SolicitudContextoConversacion solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<ComandoContexto>>([]);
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
}
