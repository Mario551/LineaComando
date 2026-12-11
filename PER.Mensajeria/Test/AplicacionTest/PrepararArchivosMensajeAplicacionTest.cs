using AplicacionTest.Fakes;
using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.API.Canal;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Salida;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.OrquestarMensajeContexto;
using PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;

namespace AplicacionTest;

public class PrepararArchivosMensajeAplicacionTest
{
    private const string UrlInfobip = "https://prueba.api.infobip.com/media/archivo-1";

    public static TheoryData<MotorBaseDatosPrueba, string> MotoresYTiposFueraDelCatalogo
    {
        get
        {
            TheoryData<MotorBaseDatosPrueba, string> casos = new();
            foreach (object[] motor in BaseDatosPrueba.Motores)
            {
                MotorBaseDatosPrueba motorPrueba = (MotorBaseDatosPrueba)motor[0];
                casos.Add(motorPrueba, "application/json");
                casos.Add(motorPrueba, "text/html");
                casos.Add(motorPrueba, "application/x-desconocido");
            }

            return casos;
        }
    }

    public static TheoryData<MotorBaseDatosPrueba, string?> MotoresYSinContentTypeReal
    {
        get
        {
            TheoryData<MotorBaseDatosPrueba, string?> casos = new();
            foreach (object[] motor in BaseDatosPrueba.Motores)
            {
                MotorBaseDatosPrueba motorPrueba = (MotorBaseDatosPrueba)motor[0];
                casos.Add(motorPrueba, null);
                casos.Add(motorPrueba, string.Empty);
            }

            return casos;
        }
    }

    public static TheoryData<MotorBaseDatosPrueba, string> MotoresYTiposFueraDelCatalogoEnMemoria
    {
        get
        {
            TheoryData<MotorBaseDatosPrueba, string> casos = new();
            foreach (object[] motor in BaseDatosPrueba.Motores)
            {
                MotorBaseDatosPrueba motorPrueba = (MotorBaseDatosPrueba)motor[0];
                casos.Add(motorPrueba, "application/json");
                casos.Add(motorPrueba, "text/html");
            }

            return casos;
        }
    }

    public static TheoryData<MotorBaseDatosPrueba, string, string> MotoresYTiposConParametrosEnCatalogo
    {
        get
        {
            TheoryData<MotorBaseDatosPrueba, string, string> casos = new();
            foreach (object[] motor in BaseDatosPrueba.Motores)
            {
                MotorBaseDatosPrueba motorPrueba = (MotorBaseDatosPrueba)motor[0];
                casos.Add(motorPrueba, "text/plain; charset=utf-8", "text/plain");
                casos.Add(motorPrueba, " image/png ; version=1 ", "image/png");
            }

            return casos;
        }
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task PrepararArchivos_ConAlmacenamiento_DebeQuedarPreparado(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/jpeg",
            estado: EstadoPreparacionArchivoConstante.Pendiente);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            new ContenidoArchivoCanal
            {
                Contenido = [1, 2, 3],
                TipoContenido = "image/png"
            });
        AlmacenamientoArchivosFalso almacenamiento = new()
        {
            UbicacionDevuelta = "2026/11/05/foto.png"
        };
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [almacenamiento],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();
        ArchivoMensajeContexto archivoContexto = Assert.Single(escenario.MensajeContexto.Archivos);

        Assert.Equal(EstadoPreparacionArchivoConstante.Preparado, archivo.IDEstadoPreparacionArchivo);
        Assert.Equal("2026/11/05/foto.png", archivo.UbicacionArchivo);
        Assert.Equal(almacenamiento.Nombre, archivo.ProveedorAlmacenamiento);
        Assert.Equal(UrlInfobip, archivo.UbicacionOrigen);
        Assert.Equal("image/png", archivo.IDTipoContenidoArchivo);
        Assert.Equal(3, archivo.TamanoBytes);
        Assert.Equal(1, archivo.IntentosPreparacion);
        Assert.NotNull(archivo.FechaPreparacion);
        Assert.Null(archivo.ErrorPreparacion);
        Assert.Equal(["image/png"], almacenamiento.TiposContenidoGuardados);
        Assert.Equal(["foto.png"], almacenamiento.NombresSugeridos);
        Assert.Equal(
            EstadoPreparacionArchivoConstante.Preparado,
            archivoContexto.EstadoPreparacion);
        Assert.Equal(new byte[] { 1, 2, 3 }, archivoContexto.Contenido);
        Assert.Equal(archivo.ID, archivoContexto.IDArchivoMensaje);
        Assert.Equal(1, obtencion.Llamadas);
        Assert.Equal(UrlInfobip, Assert.Single(obtencion.UbicacionesSolicitadas));
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task PrepararArchivos_SinAlmacenamiento_DebeQuedarEnMemoria(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/png",
            estado: EstadoPreparacionArchivoConstante.Pendiente);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            new ContenidoArchivoCanal
            {
                Contenido = [9, 8, 7],
                TipoContenido = "image/png"
            });
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();
        ArchivoMensajeContexto archivoContexto = Assert.Single(escenario.MensajeContexto.Archivos);

        Assert.Equal(EstadoPreparacionArchivoConstante.EnMemoria, archivo.IDEstadoPreparacionArchivo);
        Assert.Equal(UrlInfobip, archivo.UbicacionArchivo);
        Assert.Equal("infobip", archivo.ProveedorAlmacenamiento);
        Assert.Equal(1, archivo.IntentosPreparacion);
        Assert.Equal(EstadoPreparacionArchivoConstante.EnMemoria, archivoContexto.EstadoPreparacion);
        Assert.Equal(new byte[] { 9, 8, 7 }, archivoContexto.Contenido);
        Assert.Equal(1, obtencion.Llamadas);
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task PrepararArchivos_FallaSiempre_DebeQuedarFallidoYContinuar(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/png",
            estado: EstadoPreparacionArchivoConstante.Pendiente);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            _ => throw new InvalidOperationException("fallo simulado de descarga"));
        TimeProviderInmediatoPrueba timeProvider = new();
        RegistroLoggerPrueba registroLogger = new();
        UnitOfWorkFactoryPrueba unitOfWorkFactory = new(baseDatos);
        PrepararArchivosMensajeAplicacion prepararArchivos = CrearAplicacion(
            unitOfWorkFactory,
            [obtencion],
            [],
            timeProvider,
            registroLogger);
        FakeContextoConversacionServicio contextoConversacion =
            FakeContextoConversacionServicio.SinSalidas();
        OrquestarMensajeContextoAplicacion orquestador = new(
            unitOfWorkFactory,
            contextoConversacion,
            prepararArchivos,
            new RegistrarMensajeSalidaAplicacion(unitOfWorkFactory),
            new ColaEventosMensajeriaSalidaServicio(),
            new LoggerPrueba<OrquestarMensajeContextoAplicacion>(registroLogger));

        ResultadoOrquestarMensajeContexto resultado = await orquestador.EjecutarAsync(
            escenario.Procesamiento.ID,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();
        ArchivoMensajeContexto archivoContexto = Assert.Single(
            Assert.Single(contextoConversacion.SolicitudRecibida!.MensajesEntrantes).Archivos);

        Assert.Equal(ResultadoOrquestarMensajeContextoTipo.SinSalidas, resultado.Tipo);
        Assert.True(contextoConversacion.Ejecutado);
        Assert.Equal(3, obtencion.Llamadas);
        Assert.Equal(2, timeProvider.TemporizadoresCreados);
        Assert.Equal(EstadoPreparacionArchivoConstante.Fallido, archivo.IDEstadoPreparacionArchivo);
        Assert.Equal(3, archivo.IntentosPreparacion);
        Assert.Contains("fallo simulado de descarga", archivo.ErrorPreparacion);
        Assert.Equal(EstadoPreparacionArchivoConstante.Fallido, archivoContexto.EstadoPreparacion);
        Assert.Null(archivoContexto.Contenido);
        Assert.Contains(
            registroLogger.Entradas,
            entrada => entrada.Nivel == LogLevel.Warning
                && entrada.Mensaje.Contains("No se pudo preparar el archivo", StringComparison.Ordinal));
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task PrepararArchivos_FallaUnaVez_DebePrepararAlSegundo(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/png",
            estado: EstadoPreparacionArchivoConstante.Pendiente);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            intento => intento == 1
                ? throw new InvalidOperationException("fallo transitorio")
                : new ContenidoArchivoCanal
                {
                    Contenido = [4, 5, 6],
                    TipoContenido = "image/png"
                });
        AlmacenamientoArchivosFalso almacenamiento = new();
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [almacenamiento],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();

        Assert.Equal(2, obtencion.Llamadas);
        Assert.Equal(EstadoPreparacionArchivoConstante.Preparado, archivo.IDEstadoPreparacionArchivo);
        Assert.Equal(2, archivo.IntentosPreparacion);
        Assert.Null(archivo.ErrorPreparacion);
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task PrepararArchivos_Idempotente(MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/png",
            estado: EstadoPreparacionArchivoConstante.Preparado);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            new ContenidoArchivoCanal
            {
                Contenido = [1],
                TipoContenido = "image/png"
            });
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [new AlmacenamientoArchivosFalso()],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();

        Assert.Equal(0, obtencion.Llamadas);
        Assert.Equal(EstadoPreparacionArchivoConstante.Preparado, archivo.IDEstadoPreparacionArchivo);
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(MotoresYTiposFueraDelCatalogo))]
    public async Task PrepararArchivos_TipoRealFueraDelCatalogo_DebeQuedarFallido(
        MotorBaseDatosPrueba motor,
        string tipoContenidoReal)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/png",
            estado: EstadoPreparacionArchivoConstante.Pendiente);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            new ContenidoArchivoCanal
            {
                Contenido = [1],
                TipoContenido = tipoContenidoReal
            });
        AlmacenamientoArchivosFalso almacenamiento = new();
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [almacenamiento],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();
        ArchivoMensajeContexto archivoContexto = Assert.Single(escenario.MensajeContexto.Archivos);

        Assert.Equal(EstadoPreparacionArchivoConstante.Fallido, archivo.IDEstadoPreparacionArchivo);
        Assert.Equal(1, archivo.IntentosPreparacion);
        Assert.NotNull(archivo.ErrorPreparacion);
        Assert.Contains(tipoContenidoReal, archivo.ErrorPreparacion, StringComparison.Ordinal);
        Assert.Equal(EstadoPreparacionArchivoConstante.Fallido, archivoContexto.EstadoPreparacion);
        Assert.Null(archivoContexto.Contenido);
        Assert.Empty(almacenamiento.TiposContenidoGuardados);
        Assert.Equal(1, obtencion.Llamadas);
        Assert.Contains(
            registroLogger.Entradas,
            entrada => entrada.Nivel == LogLevel.Warning
                && entrada.Mensaje.Contains(tipoContenidoReal, StringComparison.Ordinal));
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(MotoresYSinContentTypeReal))]
    public async Task PrepararArchivos_SinContentTypeReal_DebeConservarTipoDeducido(
        MotorBaseDatosPrueba motor,
        string? tipoContenidoReal)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/png",
            estado: EstadoPreparacionArchivoConstante.Pendiente);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            new ContenidoArchivoCanal
            {
                Contenido = [1, 2, 3],
                TipoContenido = tipoContenidoReal
            });
        AlmacenamientoArchivosFalso almacenamiento = new();
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [almacenamiento],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();
        ArchivoMensajeContexto archivoContexto = Assert.Single(escenario.MensajeContexto.Archivos);

        Assert.Equal(EstadoPreparacionArchivoConstante.Preparado, archivo.IDEstadoPreparacionArchivo);
        Assert.Equal("image/png", archivo.IDTipoContenidoArchivo);
        Assert.Equal(["image/png"], almacenamiento.TiposContenidoGuardados);
        Assert.Equal(EstadoPreparacionArchivoConstante.Preparado, archivoContexto.EstadoPreparacion);
        Assert.Equal(new byte[] { 1, 2, 3 }, archivoContexto.Contenido);
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task PrepararArchivos_ReintentoPreparadoSinContenido_DebeRecargarDesdeAlmacenamiento(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        AlmacenamientoArchivosFalso almacenamiento = new();
        almacenamiento.Agregar("2026/11/05/foto.png", [4, 5, 6]);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/png",
            estado: EstadoPreparacionArchivoConstante.Preparado,
            proveedor: almacenamiento.Nombre,
            ubicacion: "2026/11/05/foto.png");
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            new ContenidoArchivoCanal { Contenido = [1], TipoContenido = "image/png" });
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [almacenamiento],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        ArchivoMensajeContexto archivoContexto = Assert.Single(escenario.MensajeContexto.Archivos);
        Assert.Equal(new byte[] { 4, 5, 6 }, archivoContexto.Contenido);
        Assert.Equal(EstadoPreparacionArchivoConstante.Preparado, archivoContexto.EstadoPreparacion);
        Assert.Equal(["2026/11/05/foto.png"], almacenamiento.Lecturas);
        Assert.Equal(0, obtencion.Llamadas);
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task PrepararArchivos_ReintentoEnMemoriaSinContenido_DebeDescargarDeNuevo(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/png",
            estado: EstadoPreparacionArchivoConstante.EnMemoria);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            new ContenidoArchivoCanal { Contenido = [7, 7], TipoContenido = "image/png" });
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();
        ArchivoMensajeContexto archivoContexto = Assert.Single(escenario.MensajeContexto.Archivos);
        Assert.Equal(new byte[] { 7, 7 }, archivoContexto.Contenido);
        Assert.Equal(EstadoPreparacionArchivoConstante.EnMemoria, archivo.IDEstadoPreparacionArchivo);
        Assert.Equal(UrlInfobip, Assert.Single(obtencion.UbicacionesSolicitadas));
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task PrepararArchivos_ReintentoEnMemoriaQueNoSeDescarga_DebeQuedarFallido(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/png",
            estado: EstadoPreparacionArchivoConstante.EnMemoria);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            _ => throw new InvalidOperationException("la url ya caducó"));
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();
        ArchivoMensajeContexto archivoContexto = Assert.Single(escenario.MensajeContexto.Archivos);
        Assert.Null(archivoContexto.Contenido);
        Assert.Equal(EstadoPreparacionArchivoConstante.Fallido, archivoContexto.EstadoPreparacion);
        Assert.Equal(EstadoPreparacionArchivoConstante.Fallido, archivo.IDEstadoPreparacionArchivo);
        Assert.Contains("caducó", archivo.ErrorPreparacion);
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(MotoresYTiposFueraDelCatalogoEnMemoria))]
    public async Task PrepararArchivos_ReintentoEnMemoriaConTipoRealFueraDelCatalogo_DebeQuedarFallido(
        MotorBaseDatosPrueba motor,
        string tipoContenidoReal)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "image/png",
            estado: EstadoPreparacionArchivoConstante.EnMemoria);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            new ContenidoArchivoCanal
            {
                Contenido = [1, 2, 3],
                TipoContenido = tipoContenidoReal
            });
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();
        ArchivoMensajeContexto archivoContexto = Assert.Single(escenario.MensajeContexto.Archivos);

        Assert.Equal(EstadoPreparacionArchivoConstante.Fallido, archivo.IDEstadoPreparacionArchivo);
        Assert.NotNull(archivo.ErrorPreparacion);
        Assert.Contains(tipoContenidoReal, archivo.ErrorPreparacion, StringComparison.Ordinal);
        Assert.Equal(EstadoPreparacionArchivoConstante.Fallido, archivoContexto.EstadoPreparacion);
        Assert.Null(archivoContexto.Contenido);
        Assert.Contains(
            registroLogger.Entradas,
            entrada => entrada.Nivel == LogLevel.Warning
                && entrada.Mensaje.Contains(tipoContenidoReal, StringComparison.Ordinal));
        registroLogger.AssertSinErrores();
    }

    [SkippableTheory]
    [MemberData(nameof(MotoresYTiposConParametrosEnCatalogo))]
    public async Task PrepararArchivos_TipoRealConParametrosEnCatalogo_DebeNormalizarYPreparar(
        MotorBaseDatosPrueba motor,
        string tipoContenidoReal,
        string tipoEsperado)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        EscenarioArchivo escenario = await CrearEscenarioAsync(
            baseDatos,
            tipoContenido: "application/octet-stream",
            estado: EstadoPreparacionArchivoConstante.Pendiente);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            new ContenidoArchivoCanal
            {
                Contenido = [10, 20],
                TipoContenido = tipoContenidoReal
            });
        AlmacenamientoArchivosFalso almacenamiento = new();
        RegistroLoggerPrueba registroLogger = new();
        PrepararArchivosMensajeAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            [obtencion],
            [almacenamiento],
            new TimeProviderInmediatoPrueba(),
            registroLogger);

        await aplicacion.EjecutarAsync([escenario.MensajeContexto], CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();
        ArchivoMensajeContexto archivoContexto = Assert.Single(escenario.MensajeContexto.Archivos);

        Assert.Equal(EstadoPreparacionArchivoConstante.Preparado, archivo.IDEstadoPreparacionArchivo);
        Assert.Equal(tipoEsperado, archivo.IDTipoContenidoArchivo);
        Assert.Equal([tipoEsperado], almacenamiento.TiposContenidoGuardados);
        Assert.Equal(EstadoPreparacionArchivoConstante.Preparado, archivoContexto.EstadoPreparacion);
        Assert.Equal(tipoEsperado, archivoContexto.TipoContenido);
        Assert.Equal(new byte[] { 10, 20 }, archivoContexto.Contenido);
        registroLogger.AssertSinErrores();
    }

    private static PrepararArchivosMensajeAplicacion CrearAplicacion(
        BaseDatosPrueba baseDatos,
        IReadOnlyCollection<IObtencionArchivoCanal> obtenciones,
        IReadOnlyCollection<IAlmacenamientoArchivosMensajeria> almacenamientos,
        TimeProvider timeProvider,
        RegistroLoggerPrueba registroLogger)
    {
        return CrearAplicacion(
            new UnitOfWorkFactoryPrueba(baseDatos),
            obtenciones,
            almacenamientos,
            timeProvider,
            registroLogger);
    }

    private static PrepararArchivosMensajeAplicacion CrearAplicacion(
        UnitOfWorkFactoryPrueba unitOfWorkFactory,
        IReadOnlyCollection<IObtencionArchivoCanal> obtenciones,
        IReadOnlyCollection<IAlmacenamientoArchivosMensajeria> almacenamientos,
        TimeProvider timeProvider,
        RegistroLoggerPrueba registroLogger)
    {
        return new PrepararArchivosMensajeAplicacion(
            unitOfWorkFactory,
            obtenciones,
            almacenamientos,
            new ConfiguracionPreparacionArchivos(),
            timeProvider,
            new LoggerPrueba<PrepararArchivosMensajeAplicacion>(registroLogger));
    }

    private static async Task<EscenarioArchivo> CrearEscenarioAsync(
        BaseDatosPrueba baseDatos,
        string tipoContenido,
        string estado,
        string proveedor = "infobip",
        string ubicacion = UrlInfobip)
    {
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();

        DAOArchivoMensaje archivo = new()
        {
            IDMensaje = mensaje.ID,
            IDTipoContenidoArchivo = tipoContenido,
            NombreArchivo = "foto.png",
            UbicacionArchivo = ubicacion,
            ProveedorAlmacenamiento = proveedor,
            IDEstadoPreparacionArchivo = estado,
            FechaCreacion = DateTime.Now
        };

        await using (MensajeriaContextoDB contexto = baseDatos.CrearContexto())
        {
            contexto.ArchivosMensaje.Add(archivo);
            await contexto.SaveChangesAsync();
        }

        MensajeEntranteContexto mensajeContexto = new()
        {
            IDMensaje = mensaje.ID,
            IDProcesamientoInternoMensaje = procesamiento.ID,
            TipoMensaje = mensaje.IDTipoMensaje,
            Contenido = mensaje.Contenido,
            FechaMensaje = mensaje.FechaMensaje,
            Archivos =
            [
                new ArchivoMensajeContexto
                {
                    IDArchivoMensaje = archivo.ID,
                    NombreArchivo = archivo.NombreArchivo,
                    TipoContenido = archivo.IDTipoContenidoArchivo,
                    UbicacionArchivo = archivo.UbicacionArchivo,
                    ProveedorAlmacenamiento = archivo.ProveedorAlmacenamiento,
                    EstadoPreparacion = archivo.IDEstadoPreparacionArchivo
                }
            ]
        };

        return new EscenarioArchivo(mensajeContexto, procesamiento);
    }

    private sealed record EscenarioArchivo(
        MensajeEntranteContexto MensajeContexto,
        DAOProcesamientoInternoMensaje Procesamiento);
}
