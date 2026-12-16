using System.Globalization;
using System.Reflection;
using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;

namespace AplicacionTest;

public class RegistrarContextoIAAplicacionTest
{
    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task ObtenerMetadataEntradasAsync_DebeCargarTodaLaLineaConInformacionTecnicaEnOrdenSinRastreo(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        (DAOMensaje mensajeMismaLinea, DAOProcesamientoInternoMensaje procesamientoMismaLinea) =
            await CrearMensajeAsync(baseDatos, mensaje.IDLineaConversacion, "segundo");
        (DAOMensaje mensajeOtraLinea, DAOProcesamientoInternoMensaje procesamientoOtraLinea) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        RegistrarContextoIAAplicacion aplicacion = new(new UnitOfWorkFactoryPrueba(baseDatos));

        await aplicacion.RegistrarMetadataEntradaAsync(
            CrearEntrada(mensaje, procesamiento, "user", "mensaje_entrada", "pregunta"),
            CancellationToken.None);
        ResultadoRegistrarDecisionContextoIA decision = await aplicacion.RegistrarDecisionAsync(
            CrearSolicitud(mensaje, procesamiento),
            CrearInformacionTecnicaLlamadaIA(),
            CrearEntrada(mensaje, procesamiento, "assistant", "decision_comando", "decision"),
            null,
            CancellationToken.None);
        await aplicacion.RegistrarMetadataEntradaAsync(
            CrearEntrada(mensaje, procesamiento, "tool", "resultado_comando", "resultado"),
            CancellationToken.None);
        await aplicacion.RegistrarMetadataEntradaAsync(
            CrearEntrada(mensajeMismaLinea, procesamientoMismaLinea, "user", "mensaje_entrada", "segunda pregunta"),
            CancellationToken.None);
        await aplicacion.RegistrarMetadataEntradaAsync(
            CrearEntrada(mensajeOtraLinea, procesamientoOtraLinea, "user", "mensaje_entrada", "otra linea"),
            CancellationToken.None);

        IReadOnlyList<MetadataEntradaContextoIA> entradas = await aplicacion.ObtenerMetadataEntradasAsync(
            mensaje.IDLineaConversacion,
            CancellationToken.None);
        IReadOnlyList<MetadataEntradaContextoIA> entradasPrimerProcesamiento =
            await aplicacion.ObtenerMetadataEntradasProcesamientoAsync(
                mensaje.IDLineaConversacion,
                procesamiento.ID,
                CancellationToken.None);

        Assert.Equal(4, entradas.Count);
        Assert.Equal([1, 2, 3, 4], entradas.Select(entrada => entrada.Orden));
        Assert.All(entradas, entrada => Assert.Equal(mensaje.IDLineaConversacion, entrada.IDLineaConversacion));
        Assert.Equal(3, entradasPrimerProcesamiento.Count);
        Assert.All(
            entradasPrimerProcesamiento,
            entrada => Assert.Equal(procesamiento.ID, entrada.IDProcesamientoInternoMensaje));
        Assert.All(entradas, entrada => Assert.NotEqual(default, entrada.FechaCreacion));
        MetadataEntradaContextoIA metadataEntradaDecision = Assert.Single(
            entradas,
            entrada => entrada.ID == decision.MetadataEntradaDecision.ID);
        Assert.NotNull(metadataEntradaDecision.InformacionTecnicaLlamadaIA);
        Assert.Equal("razonamiento de prueba", metadataEntradaDecision.InformacionTecnicaLlamadaIA.Reasoning);
        Assert.Equal("finish", metadataEntradaDecision.InformacionTecnicaLlamadaIA.FinishReason);
        Assert.Empty(contexto.ChangeTracker.Entries());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarDecisionAsync_EntradaInvalida_DebeRevertirInformacionTecnicaYLiberarRastreo(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        RegistrarContextoIAAplicacion aplicacion = new(new UnitOfWorkFactoryPrueba(baseDatos));
        SolicitudRegistrarMetadataEntradaContextoIA entrada = CrearEntrada(
            mensaje,
            procesamiento,
            "rol_inexistente",
            "decision_comando",
            "decision invalida");

        await Assert.ThrowsAsync<DbUpdateException>(
            () => aplicacion.RegistrarDecisionAsync(
                CrearSolicitud(mensaje, procesamiento),
                CrearInformacionTecnicaLlamadaIA(),
                entrada,
                null,
                CancellationToken.None));

        Assert.Empty(contexto.ChangeTracker.Entries());
        Assert.Equal(
            0,
            await contexto.InformacionTecnicaLlamadasIALineaConversacion.AsNoTracking().CountAsync());
        Assert.Equal(
            0,
            await contexto.MetadataEntradasContextoIA.AsNoTracking().CountAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarDecisionAsync_ConEjecucion_DebeCrearYCerrarIntentoAtomicamente(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        RegistrarContextoIAAplicacion aplicacion = new(new UnitOfWorkFactoryPrueba(baseDatos));

        ResultadoRegistrarDecisionContextoIA registro = await aplicacion.RegistrarDecisionAsync(
            CrearSolicitud(mensaje, procesamiento),
            CrearInformacionTecnicaLlamadaIA(),
            CrearEntrada(mensaje, procesamiento, "assistant", "decision_comando", "decision"),
            new SolicitudPrepararEjecucionComandoContexto
            {
                ProveedorEjecucion = "lineacomando",
                CodigoComando = "pedido consultar",
                ParametrosJson = "{\"pedido\":\"54013\"}"
            },
            CancellationToken.None);

        EjecucionComandoContexto ejecucion = Assert.IsType<EjecucionComandoContexto>(registro.EjecucionComando);
        Assert.Equal(EstadosEjecucionComandoContexto.Preparada, ejecucion.Estado);
        Assert.True(ejecucion.Activa);

        MetadataEntradaContextoIA metadataEntradaResultado = await aplicacion.RegistrarMetadataResultadoComandoAsync(
            ejecucion.ID,
            CrearEntrada(mensaje, procesamiento, "tool", "resultado_comando", "pedido encontrado"),
            Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando("pedido encontrado")),
            plan: null,
            CancellationToken.None);

        DAOEjecucionComandoContexto dao = await contexto.EjecucionesComandoContexto.AsNoTracking().SingleAsync();
        Assert.Equal(EstadosEjecucionComandoContexto.Completada, dao.IDEstadoEjecucionComandoContexto);
        Assert.False(dao.Activa);
        Assert.Equal(metadataEntradaResultado.ID, dao.IDMetadataEntradaResultadoContextoIA);
        Assert.Equal(0, await contexto.ElementosMultimediaContexto.AsNoTracking().CountAsync());
        Assert.Empty(contexto.ChangeTracker.Entries());

        ConstructorInfo constructor = Assert.Single(typeof(RegistrarContextoIAAplicacion).GetConstructors());
        ParameterInfo parametro = Assert.Single(constructor.GetParameters());
        Assert.Equal(typeof(IUnitOfWorkFactory), parametro.ParameterType);
    }

    [Theory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMetadataResultadoComandoAsync_ConPlanMultimedia_DebePersistirTablaHijaUtcYRehidratar(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        RegistrarContextoIAAplicacion aplicacion = new(new UnitOfWorkFactoryPrueba(baseDatos));

        ResultadoRegistrarDecisionContextoIA registro = await aplicacion.RegistrarDecisionAsync(
            CrearSolicitud(mensaje, procesamiento),
            CrearInformacionTecnicaLlamadaIA(),
            CrearEntrada(mensaje, procesamiento, "assistant", "decision_comando", "decision"),
            new SolicitudPrepararEjecucionComandoContexto
            {
                ProveedorEjecucion = "lineacomando",
                CodigoComando = "factura obtener",
                ParametrosJson = "{\"id\":\"99\"}"
            },
            CancellationToken.None);
        EjecucionComandoContexto ejecucion = Assert.IsType<EjecucionComandoContexto>(registro.EjecucionComando);

        DateTimeOffset vigenteOriginal = DateTimeOffset.Parse(
            "2026-12-20T15:00:00-05:00",
            CultureInfo.InvariantCulture);
        DateTimeOffset vigenteEsperadaUtc = DateTimeOffset.Parse(
            "2026-12-20T20:00:00Z",
            CultureInfo.InvariantCulture);
        PlanProcesamientoResultadoComando plan = new()
        {
            ContenidoParaIA = "[doc-1] documento (pdf)",
            ElementosMultimedia =
            [
                new ElementoMultimediaContexto
                {
                    Orden = 1,
                    Identificador = "doc-1",
                    TipoMensaje = "documento",
                    Mime = "application/pdf",
                    Extension = "pdf",
                    Proveedor = "s3-privado",
                    Clave = "tenants/99/factura.pdf",
                    NombreArchivo = "factura.pdf",
                    TamanoBytes = 4096,
                    Pie = "Factura mensual",
                    VigenteHasta = vigenteOriginal
                }
            ]
        };
        ResultadoMultimediaComando multimedia = ResultadoMultimediaComando.DesdeElemento(
            new ElementoMultimedia
            {
                Identificador = "doc-1",
                TipoContenido = TipoContenidoMultimedia.DocumentoPdf,
                Referencia = new ReferenciaMultimedia
                {
                    Proveedor = "s3-privado",
                    Clave = "tenants/99/factura.pdf"
                },
                NombreArchivo = "factura.pdf",
                TamanoBytes = 4096,
                Pie = "Factura mensual"
            },
            vigenteHasta: vigenteOriginal);

        MetadataEntradaContextoIA metadataEntradaResultado = await aplicacion.RegistrarMetadataResultadoComandoAsync(
            ejecucion.ID,
            CrearEntrada(mensaje, procesamiento, "tool", "resultado_comando", plan.ContenidoParaIA),
            Resultado<IResultadoComandoContexto>.Exito(multimedia),
            plan,
            CancellationToken.None);

        DAOMetadataEntradaContextoIA entradaBd = await contexto.MetadataEntradasContextoIA
            .AsNoTracking()
            .SingleAsync(entrada => entrada.ID == metadataEntradaResultado.ID);
        Assert.Equal("[doc-1] documento (pdf)", entradaBd.Contenido);
        Assert.DoesNotContain("tenants/99/factura.pdf", entradaBd.Contenido);
        Assert.DoesNotContain("s3-privado", entradaBd.Contenido);

        List<DAOElementoMultimediaContexto> filasHijas = await contexto.ElementosMultimediaContexto
            .AsNoTracking()
            .Where(elemento => elemento.IDMetadataEntradaContextoIA == metadataEntradaResultado.ID)
            .ToListAsync();
        DAOElementoMultimediaContexto filaHija = Assert.Single(filasHijas);
        Assert.Equal(metadataEntradaResultado.ID, filaHija.IDMetadataEntradaContextoIA);
        Assert.Equal(1, filaHija.Orden);
        Assert.Equal("doc-1", filaHija.Identificador);
        Assert.Equal("documento", filaHija.TipoMensaje);
        Assert.Equal("application/pdf", filaHija.Mime);
        Assert.Equal("pdf", filaHija.Extension);
        Assert.Equal("s3-privado", filaHija.Proveedor);
        Assert.Equal("tenants/99/factura.pdf", filaHija.Clave);
        Assert.Equal("factura.pdf", filaHija.NombreArchivo);
        Assert.Equal(4096, filaHija.TamanoBytes);
        Assert.Equal("Factura mensual", filaHija.Pie);
        Assert.Equal(new DateTime(2026, 12, 20, 20, 0, 0), filaHija.VigenteHasta);
        Assert.Empty(contexto.ChangeTracker.Entries());

        ElementoMultimediaContexto elementoEnMemoria = Assert.Single(metadataEntradaResultado.ElementosMultimedia);
        Assert.Equal("doc-1", elementoEnMemoria.Identificador);
        Assert.Equal("s3-privado", elementoEnMemoria.Proveedor);
        Assert.Equal("tenants/99/factura.pdf", elementoEnMemoria.Clave);
        Assert.Equal("factura.pdf", elementoEnMemoria.NombreArchivo);
        Assert.Equal(vigenteEsperadaUtc, elementoEnMemoria.VigenteHasta);
        Assert.Equal(TimeSpan.Zero, elementoEnMemoria.VigenteHasta!.Value.Offset);

        IReadOnlyList<MetadataEntradaContextoIA> entradasReleidas = await aplicacion.ObtenerMetadataEntradasAsync(
            mensaje.IDLineaConversacion,
            CancellationToken.None);
        MetadataEntradaContextoIA entradaReleida = Assert.Single(
            entradasReleidas,
            entrada => entrada.ID == metadataEntradaResultado.ID);
        ElementoMultimediaContexto elementoReleido = Assert.Single(entradaReleida.ElementosMultimedia);
        Assert.Equal(1, elementoReleido.Orden);
        Assert.Equal("doc-1", elementoReleido.Identificador);
        Assert.Equal("documento", elementoReleido.TipoMensaje);
        Assert.Equal("application/pdf", elementoReleido.Mime);
        Assert.Equal("pdf", elementoReleido.Extension);
        Assert.Equal("s3-privado", elementoReleido.Proveedor);
        Assert.Equal("tenants/99/factura.pdf", elementoReleido.Clave);
        Assert.Equal("factura.pdf", elementoReleido.NombreArchivo);
        Assert.Equal(4096, elementoReleido.TamanoBytes);
        Assert.Equal("Factura mensual", elementoReleido.Pie);
        Assert.Equal(vigenteEsperadaUtc, elementoReleido.VigenteHasta);
        Assert.Equal(TimeSpan.Zero, elementoReleido.VigenteHasta!.Value.Offset);
        Assert.Empty(contexto.ChangeTracker.Entries());
    }

    [Theory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMetadataResultadoComandoAsync_ElementoInvalido_DebeRevertirMetadataYEjecucion(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        RegistrarContextoIAAplicacion aplicacion = new(new UnitOfWorkFactoryPrueba(baseDatos));

        ResultadoRegistrarDecisionContextoIA registro = await aplicacion.RegistrarDecisionAsync(
            CrearSolicitud(mensaje, procesamiento),
            CrearInformacionTecnicaLlamadaIA(),
            CrearEntrada(mensaje, procesamiento, "assistant", "decision_comando", "decision"),
            new SolicitudPrepararEjecucionComandoContexto
            {
                ProveedorEjecucion = "lineacomando",
                CodigoComando = "factura obtener",
                ParametrosJson = "{\"id\":\"99\"}"
            },
            CancellationToken.None);
        EjecucionComandoContexto ejecucion = Assert.IsType<EjecucionComandoContexto>(registro.EjecucionComando);

        PlanProcesamientoResultadoComando planInvalido = new()
        {
            ContenidoParaIA = "[doc-1] documento (pdf)",
            ElementosMultimedia =
            [
                new ElementoMultimediaContexto
                {
                    Orden = 1,
                    Identificador = "doc-1",
                    TipoMensaje = "documento",
                    Mime = "application/pdf",
                    Extension = "pdf",
                    Proveedor = new string('p', 65),
                    Clave = "tenants/99/factura.pdf"
                }
            ]
        };

        await Assert.ThrowsAsync<DbUpdateException>(
            () => aplicacion.RegistrarMetadataResultadoComandoAsync(
                ejecucion.ID,
                CrearEntrada(mensaje, procesamiento, "tool", "resultado_comando", planInvalido.ContenidoParaIA),
                Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando(planInvalido.ContenidoParaIA)),
                planInvalido,
                CancellationToken.None));

        Assert.Equal(
            0,
            await contexto.MetadataEntradasContextoIA
                .AsNoTracking()
                .CountAsync(entrada => entrada.IDTipoEntradaContextoIA == "resultado_comando"));
        Assert.Equal(0, await contexto.ElementosMultimediaContexto.AsNoTracking().CountAsync());
        DAOEjecucionComandoContexto daoEjecucion = await contexto.EjecucionesComandoContexto
            .AsNoTracking()
            .SingleAsync(ejecucionActual => ejecucionActual.ID == ejecucion.ID);
        Assert.Equal(EstadosEjecucionComandoContexto.Preparada, daoEjecucion.IDEstadoEjecucionComandoContexto);
        Assert.True(daoEjecucion.Activa);
        Assert.Null(daoEjecucion.IDMetadataEntradaResultadoContextoIA);
        Assert.Empty(contexto.ChangeTracker.Entries());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarDecisionAsync_EjecucionInvalida_DebeRevertirDecisionCompleta(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        RegistrarContextoIAAplicacion aplicacion = new(new UnitOfWorkFactoryPrueba(baseDatos));

        await Assert.ThrowsAsync<DbUpdateException>(() => aplicacion.RegistrarDecisionAsync(
            CrearSolicitud(mensaje, procesamiento),
            CrearInformacionTecnicaLlamadaIA(),
            CrearEntrada(mensaje, procesamiento, "assistant", "decision_comando", "decision"),
            new SolicitudPrepararEjecucionComandoContexto
            {
                ProveedorEjecucion = new string('x', 65),
                CodigoComando = "pedido consultar",
                ParametrosJson = "{}"
            },
            CancellationToken.None));

        Assert.Equal(0, await contexto.InformacionTecnicaLlamadasIALineaConversacion.AsNoTracking().CountAsync());
        Assert.Equal(0, await contexto.MetadataEntradasContextoIA.AsNoTracking().CountAsync());
        Assert.Equal(0, await contexto.EjecucionesComandoContexto.AsNoTracking().CountAsync());
        Assert.Empty(contexto.ChangeTracker.Entries());
    }

    private static async Task<(DAOMensaje Mensaje, DAOProcesamientoInternoMensaje Procesamiento)> CrearMensajeAsync(
        BaseDatosPrueba baseDatos,
        long idLineaConversacion,
        string sufijo)
    {
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DateTime fecha = DateTime.Now;
        DAOMensaje mensaje = new()
        {
            IDLineaConversacion = idLineaConversacion,
            IDTipoMensaje = "texto",
            IDDireccionMensaje = "entrada",
            Contenido = $"mensaje {sufijo}",
            IdentificadorExternoMensaje = $"contexto_{sufijo}_{Guid.NewGuid():N}",
            FechaMensaje = fecha,
            FechaCreacion = fecha,
            FechaActualizacion = fecha
        };
        contexto.Mensajes.Add(mensaje);
        await contexto.SaveChangesAsync();

        DAOProcesamientoInternoMensaje procesamiento = new()
        {
            IDMensaje = mensaje.ID,
            IDTipoProcesamientoInternoMensaje = "orquestar_entrada",
            IDEstadoProcesamientoInternoMensaje = "pendiente",
            FechaCreacion = fecha
        };
        contexto.ProcesamientosInternosMensaje.Add(procesamiento);
        await contexto.SaveChangesAsync();
        return (mensaje, procesamiento);
    }

    private static SolicitudContextoConversacion CrearSolicitud(
        DAOMensaje mensaje,
        DAOProcesamientoInternoMensaje procesamiento)
    {
        return new SolicitudContextoConversacion
        {
            IDProcesamientoInternoMensaje = procesamiento.ID,
            IDMensaje = mensaje.ID,
            IDLineaConversacion = mensaje.IDLineaConversacion,
            TipoMensaje = mensaje.IDTipoMensaje,
            Contenido = mensaje.Contenido,
            FechaMensaje = mensaje.FechaMensaje
        };
    }

    private static SolicitudRegistrarMetadataEntradaContextoIA CrearEntrada(
        DAOMensaje mensaje,
        DAOProcesamientoInternoMensaje procesamiento,
        string rol,
        string tipo,
        string contenido)
    {
        return new SolicitudRegistrarMetadataEntradaContextoIA
        {
            IDLineaConversacion = mensaje.IDLineaConversacion,
            IDMensaje = mensaje.ID,
            IDProcesamientoInternoMensaje = procesamiento.ID,
            IDRolContextoIA = rol,
            IDTipoEntradaContextoIA = tipo,
            Contenido = contenido,
            FechaEntrada = mensaje.FechaMensaje
        };
    }

    private static InformacionTecnicaLlamadaIAContexto CrearInformacionTecnicaLlamadaIA()
    {
        return new InformacionTecnicaLlamadaIAContexto
        {
            Proveedor = "proveedor_prueba",
            Modelo = "modelo_prueba",
            Adaptador = "adaptador_prueba",
            Iteracion = 1,
            AccionDecidida = nameof(AccionContextoTipo.Comando),
            FinishReason = "finish",
            RequestJson = "{}",
            ResponseJson = "{}",
            Content = "decision",
            Reasoning = "razonamiento de prueba"
        };
    }
}
