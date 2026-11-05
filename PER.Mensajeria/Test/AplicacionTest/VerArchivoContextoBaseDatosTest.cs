using System.Text.Json;
using AplicacionTest.Fakes;
using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;
using PER.Mensajeria.Aplicacion.Contexto.VerArchivoContexto;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO.IntencionOpenRouter;

namespace AplicacionTest;

/// <summary>
/// Pruebas de base de datos de la accion ver_archivo: pertenencia a la
/// conversacion, estado de preparacion y envio del medio en el turno.
/// </summary>
public class VerArchivoContextoBaseDatosTest
{
    private static readonly byte[] ContenidoImagen = [1, 2, 3, 4, 5];

    public static IEnumerable<object[]> CasosNoGuardado
    {
        get
        {
            foreach (object[] motor in BaseDatosPrueba.Motores)
            {
                yield return [EstadoPreparacionArchivoConstante.EnMemoria, motor[0]];
                yield return [EstadoPreparacionArchivoConstante.Fallido, motor[0]];
            }
        }
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task VerArchivo_ArchivoDeLaConversacion_DebeAdjuntarseYContinuar(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        AlmacenamientoArchivosFalso almacenamiento = new();
        almacenamiento.Agregar("almacen/foto.png", ContenidoImagen);
        long idArchivo = await CrearArchivoAsync(
            baseDatos,
            mensaje.ID,
            "image/png",
            EstadoPreparacionArchivoConstante.Preparado,
            "almacen/foto.png",
            almacenamiento.Nombre);
        MiMoOpenRouterAdaptador adaptador = new(
            new ConfiguracionMiMoOpenRouter("Prompt de prueba"),
            LectorMensajesSalientesPrueba.Crear(),
            almacenamientos: [almacenamiento]);
        IntencionCapturaFake intencion = new(
            adaptador,
            ResultadoIntencionContexto.VerArchivo(
                CrearInformacionTecnica(AccionContextoTipo.VerArchivo),
                JsonSerializer.Serialize(new { accion = "ver_archivo", idArchivo }),
                idArchivo,
                "call-ver-1"),
            ResultadoIntencionContexto.NoResponder(
                CrearInformacionTecnica(AccionContextoTipo.NoResponder),
                "no_responder"));
        ContextoConversacionServicio servicio = CrearServicio(
            baseDatos,
            almacenamiento,
            intencion);

        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        solicitud.IDConversacion = await ObtenerIDConversacionAsync(
            baseDatos,
            mensaje.IDLineaConversacion);
        ResultadoContextoConversacion resultado = await servicio.ResolverAsync(
            solicitud,
            CancellationToken.None);

        Assert.Equal(ResultadoContextoConversacionTipo.SinSalidas, resultado.TipoResultado);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOMetadataEntradaContextoIA> entradas = await contexto.MetadataEntradasContextoIA
            .AsNoTracking()
            .Where(entrada => entrada.IDLineaConversacion == mensaje.IDLineaConversacion)
            .OrderBy(entrada => entrada.Orden)
            .ToListAsync();

        DAOMetadataEntradaContextoIA decision = Assert.Single(
            entradas,
            entrada => entrada.IDTipoEntradaContextoIA == "decision_ver_archivo");
        DAOMetadataEntradaContextoIA resultadoArchivo = Assert.Single(
            entradas,
            entrada => entrada.IDTipoEntradaContextoIA == "resultado_ver_archivo");
        Assert.Equal("call-ver-1", decision.ToolCallID);
        Assert.Equal(decision.ToolCallID, resultadoArchivo.ToolCallID);
        Assert.Equal(idArchivo, resultadoArchivo.IDArchivoMensaje);
        Assert.Contains("adjunto", resultadoArchivo.Contenido);
        Assert.Single(almacenamiento.Lecturas);

        Assert.Equal(2, intencion.Peticiones.Count);
        DTOOpenRouterMensaje mensajeMedio = intencion.Peticiones[1].Mensajes.Single(
            candidato => candidato.Rol == "user" && candidato.Contenido?.Partes is not null);
        DTOOpenRouterParteContenido parteImagen = Assert.Single(
            mensajeMedio.Contenido!.Partes!,
            parte => parte.Tipo == "image_url");
        Assert.Equal(
            $"data:image/png;base64,{Convert.ToBase64String(ContenidoImagen)}",
            parteImagen.ImagenUrl!.Url);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task VerArchivo_ArchivoDeOtraConversacion_DebeRechazarse(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        (DAOMensaje mensajeAjeno, _) = await baseDatos.CrearMensajeEntradaPendienteAsync();
        AlmacenamientoArchivosFalso almacenamiento = new();
        almacenamiento.Agregar("almacen/ajeno.png", ContenidoImagen);
        long idArchivo = await CrearArchivoAsync(
            baseDatos,
            mensajeAjeno.ID,
            "image/png",
            EstadoPreparacionArchivoConstante.Preparado,
            "almacen/ajeno.png",
            almacenamiento.Nombre);
        IntencionCapturaFake intencion = new(
            new MiMoOpenRouterAdaptador(
                new ConfiguracionMiMoOpenRouter("Prompt de prueba"),
                LectorMensajesSalientesPrueba.Crear(),
                almacenamientos: [almacenamiento]),
            ResultadoIntencionContexto.VerArchivo(
                CrearInformacionTecnica(AccionContextoTipo.VerArchivo),
                JsonSerializer.Serialize(new { accion = "ver_archivo", idArchivo }),
                idArchivo,
                "call-ver-1"),
            ResultadoIntencionContexto.NoResponder(
                CrearInformacionTecnica(AccionContextoTipo.NoResponder),
                "no_responder"));
        ContextoConversacionServicio servicio = CrearServicio(
            baseDatos,
            almacenamiento,
            intencion);

        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        solicitud.IDConversacion = await ObtenerIDConversacionAsync(
            baseDatos,
            mensaje.IDLineaConversacion);
        ResultadoContextoConversacion resultado = await servicio.ResolverAsync(
            solicitud,
            CancellationToken.None);

        Assert.Equal(ResultadoContextoConversacionTipo.SinSalidas, resultado.TipoResultado);
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMetadataEntradaContextoIA resultadoArchivo = await contexto.MetadataEntradasContextoIA
            .AsNoTracking()
            .SingleAsync(entrada =>
                entrada.IDLineaConversacion == mensaje.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == "resultado_ver_archivo");
        Assert.Contains("otra conversacion", resultadoArchivo.Contenido);
        Assert.Empty(almacenamiento.Lecturas);
    }

    [SkippableTheory]
    [MemberData(nameof(CasosNoGuardado))]
    public async Task VerArchivo_NoGuardado_DebeIndicarlo(
        string estado,
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        AlmacenamientoArchivosFalso almacenamiento = new();
        long idArchivo = await CrearArchivoAsync(
            baseDatos,
            mensaje.ID,
            "image/png",
            estado,
            "almacen/foto.png",
            almacenamiento.Nombre);
        IntencionCapturaFake intencion = new(
            new MiMoOpenRouterAdaptador(
                new ConfiguracionMiMoOpenRouter("Prompt de prueba"),
                LectorMensajesSalientesPrueba.Crear(),
                almacenamientos: [almacenamiento]),
            ResultadoIntencionContexto.VerArchivo(
                CrearInformacionTecnica(AccionContextoTipo.VerArchivo),
                JsonSerializer.Serialize(new { accion = "ver_archivo", idArchivo }),
                idArchivo,
                "call-ver-1"),
            ResultadoIntencionContexto.NoResponder(
                CrearInformacionTecnica(AccionContextoTipo.NoResponder),
                "no_responder"));
        ContextoConversacionServicio servicio = CrearServicio(
            baseDatos,
            almacenamiento,
            intencion);

        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        solicitud.IDConversacion = await ObtenerIDConversacionAsync(
            baseDatos,
            mensaje.IDLineaConversacion);
        ResultadoContextoConversacion resultado = await servicio.ResolverAsync(
            solicitud,
            CancellationToken.None);

        Assert.Equal(ResultadoContextoConversacionTipo.SinSalidas, resultado.TipoResultado);
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMetadataEntradaContextoIA resultadoArchivo = await contexto.MetadataEntradasContextoIA
            .AsNoTracking()
            .SingleAsync(entrada =>
                entrada.IDLineaConversacion == mensaje.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == "resultado_ver_archivo");
        Assert.Contains("no esta guardado", resultadoArchivo.Contenido);
        Assert.Empty(almacenamiento.Lecturas);
    }

    private static ContextoConversacionServicio CrearServicio(
        BaseDatosPrueba baseDatos,
        AlmacenamientoArchivosFalso almacenamiento,
        IIntencionContextoConversacionServicio intencion)
    {
        RegistrarContextoIAAplicacion registrar = new(new UnitOfWorkFactoryPrueba(baseDatos));
        CapacidadesModeloIA capacidades = new()
        {
            Imagen = true,
            Audio = true,
            Video = true
        };
        ConfiguracionContextoConversacion configuracion = new();

        return new ContextoConversacionServicio(
            [],
            intencion,
            new SinCatalogoComandosFake(),
            new SinEjecucionComandosFake(),
            new SinConsultaMensajesAnterioresFake(),
            registrar,
            RenderizadorMensajeContextoPrueba.Crear(),
            new SinCompactacionFake(),
            configuracion,
            new VerArchivoContextoAplicacion(
                new UnitOfWorkFactoryPrueba(baseDatos),
                [almacenamiento],
                capacidades,
                configuracion));
    }

    private static async Task<long> CrearArchivoAsync(
        BaseDatosPrueba baseDatos,
        long idMensaje,
        string tipoContenido,
        string estado,
        string ubicacion,
        string proveedor)
    {
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = new()
        {
            IDMensaje = idMensaje,
            IDTipoContenidoArchivo = tipoContenido,
            NombreArchivo = "foto.png",
            TamanoBytes = ContenidoImagen.LongLength,
            UbicacionArchivo = ubicacion,
            ProveedorAlmacenamiento = proveedor,
            IDEstadoPreparacionArchivo = estado,
            FechaCreacion = DateTime.Now
        };
        contexto.ArchivosMensaje.Add(archivo);
        await contexto.SaveChangesAsync();
        return archivo.ID;
    }

    private static async Task<long> ObtenerIDConversacionAsync(
        BaseDatosPrueba baseDatos,
        long idLineaConversacion)
    {
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        return await contexto.LineasConversacion
            .AsNoTracking()
            .Where(linea => linea.ID == idLineaConversacion)
            .Select(linea => linea.IDConversacion)
            .SingleAsync();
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
            IDLineaConversacion = mensaje.IDLineaConversacion,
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

    private sealed class IntencionCapturaFake : IIntencionContextoConversacionServicio
    {
        private readonly MiMoOpenRouterAdaptador adaptador;
        private readonly Queue<ResultadoIntencionContexto> resultados;

        public IntencionCapturaFake(
            MiMoOpenRouterAdaptador adaptador,
            params ResultadoIntencionContexto[] resultados)
        {
            this.adaptador = adaptador;
            this.resultados = new Queue<ResultadoIntencionContexto>(resultados);
        }

        public List<DTOOpenRouterSolicitudChat> Peticiones { get; } = [];

        public Task<ResultadoIntencionContexto> DecidirAsync(
            SolicitudIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            Peticiones.Add(adaptador.CrearSolicitudDecision(solicitud));
            return Task.FromResult(resultados.Dequeue());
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
