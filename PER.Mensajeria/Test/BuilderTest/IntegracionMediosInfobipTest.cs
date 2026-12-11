using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using BuilderTest.Infraestructura;
using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO.IntencionOpenRouter;
using PER.Mensajeria.Entidad.Infobip.DAO;
using PER.Mensajeria.Entidad.Infobip.DTO;
using PER.Mensajeria.Servicio.Orquestador;

namespace BuilderTest;

/// <summary>
/// Pruebas E2E de la fase 5 con Infobip simulado: medios entrantes descargados y
/// enviados a la IA, catalogo multimedia de comandos en sus dos formas y politica
/// de reintento de medios salientes. La IA simulada construye la misma solicitud
/// que el adaptador de MiMo para comprobar las partes que recibe el modelo.
/// </summary>
public class IntegracionMediosInfobipTest
{
    private const string Remitente = "573163432479";
    private const string NombreProveedorUrl = "catalogo";
    private const string PromptAgentePrueba = "Eres un agente de prueba breve.";

    /// <summary>
    /// Inactividad de las pruebas que esperan varios mensajes en un mismo lote.
    /// Es holgada a proposito: el lote debe formarse aunque la maquina este cargada
    /// y la publicacion de los dos eventos no sea simultanea.
    /// </summary>
    private static readonly TimeSpan TiempoInactividadLoteMedios = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan IntervaloSondeo = TimeSpan.FromMilliseconds(100);

    public static IEnumerable<object[]> Motores
    {
        get
        {
            yield return [MotorBaseDatosMigracion.PostgreSql];
            yield return [MotorBaseDatosMigracion.SqlServer];
        }
    }

    public static IEnumerable<object[]> MotoresYFallos
    {
        get
        {
            yield return [MotorBaseDatosMigracion.PostgreSql, false];
            yield return [MotorBaseDatosMigracion.SqlServer, false];
            yield return [MotorBaseDatosMigracion.PostgreSql, true];
            yield return [MotorBaseDatosMigracion.SqlServer, true];
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task ImagenYPregunta_IADebeRecibirLaImagen(
        MotorBaseDatosMigracion motor)
    {
        await using EscenarioMediosPrueba escenario = await EscenarioMediosPrueba.CrearAsync(
            motor,
            new OpcionesEscenarioMedios
            {
                ConAlmacenamiento = true,
                TiempoInactividad = TiempoInactividadLoteMedios,
                AccionesIa = [AccionIaPrueba.ResponderTexto("Es un gato.")]
            });
        using CancellationTokenSource timeout = new(EsperaMaxima);
        string messageIdImagen = $"infobip-imagen-{Guid.NewGuid():N}";
        byte[] contenido = escenario.ContenidoDescarga;

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            // La imagen y la pregunta llegan en el mismo webhook, como cuando Infobip
            // agrupa varios mensajes en una sola notificacion. El lote espera un
            // tiempo de inactividad holgado (no una espera fija) para que el segundo
            // mensaje se una aunque la maquina este cargada.
            await escenario.Receptor.RecibirAsync(
                CrearWebhookConResultados(
                    CrearResultadoMedio(
                        escenario.Cuenta,
                        messageIdImagen,
                        "IMAGE",
                        escenario.UrlMedia("imagen.png"),
                        "un gato"),
                    CrearResultadoTexto(
                        escenario.Cuenta,
                        $"infobip-pregunta-{Guid.NewGuid():N}",
                        "¿qué es esto?")),
                timeout.Token);

            ObservacionIaPrueba observacion = await escenario
                .EsperarSolicitudIaAsync(1, timeout.Token);
            DAOMensaje mensajeImagen = await escenario.EsperarMensajeEntradaAsync(
                messageIdImagen,
                timeout.Token);
            DAOArchivoMensaje archivo = await escenario.EsperarArchivoEntradaAsync(
                mensajeImagen.ID,
                timeout.Token);

            Assert.Equal(
                EstadoPreparacionArchivoConstante.Preparado,
                archivo.IDEstadoPreparacionArchivo);
            Assert.Equal(AlmacenamientoArchivosDisco.NombreAlmacenamiento, archivo.ProveedorAlmacenamiento);
            Assert.Equal("image/png", archivo.IDTipoContenidoArchivo);
            Assert.False(Path.IsPathRooted(archivo.UbicacionArchivo));
            Assert.True(File.Exists(escenario.RutaAlmacenada(archivo.UbicacionArchivo)));
            Assert.Equal(contenido, await File.ReadAllBytesAsync(
                escenario.RutaAlmacenada(archivo.UbicacionArchivo),
                timeout.Token));

            Assert.Equal(
                $"[imagen png · archivo {archivo.ID}] Pie: «un gato»",
                ObtenerTextoEntrada(observacion, "mensaje_entrada", mensajeImagen.ID));
            Assert.Contains(
                observacion.Entradas,
                entrada => entrada.TipoEntrada == "mensaje_entrada"
                    && entrada.Contenido == "¿qué es esto?");
            DTOOpenRouterMensaje mensajeIa = ObtenerMensajeIa(
                observacion,
                $"[imagen png · archivo {archivo.ID}]");
            DTOOpenRouterParteContenido parteImagen = Assert.Single(
                mensajeIa.Contenido!.Partes!,
                parte => parte.Tipo == "image_url");
            Assert.Equal(
                $"data:image/png;base64,{Convert.ToBase64String(contenido)}",
                parteImagen.ImagenUrl!.Url);
            AdjuntoObservado adjunto = Assert.Single(observacion.Adjuntos);
            Assert.Equal(ClaseContenidoArchivoIA.Imagen, adjunto.Clase);
            Assert.Equal(archivo.ID, adjunto.IDArchivoMensaje);
            Assert.Contains(
                "contexto_ver_archivo",
                observacion.Herramientas);

            await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Texto,
                "Es un gato.",
                timeout.Token);
            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task ImagenSinAlmacenamiento_DebeLlegarEnMemoria(
        MotorBaseDatosMigracion motor)
    {
        await using EscenarioMediosPrueba escenario = await EscenarioMediosPrueba.CrearAsync(
            motor,
            new OpcionesEscenarioMedios
            {
                ConAlmacenamiento = false,
                TiempoInactividad = TiempoInactividadLoteMedios,
                AccionesIa = [AccionIaPrueba.ResponderTexto("Es un gato.")]
            });
        using CancellationTokenSource timeout = new(EsperaMaxima);
        string messageIdImagen = $"infobip-imagen-{Guid.NewGuid():N}";

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            // Igual que en ImagenYPregunta_IADebeRecibirLaImagen: ambos mensajes
            // viajan en el mismo webhook y el lote usa una inactividad holgada para
            // no depender de la latencia entre dos llamadas separadas.
            await escenario.Receptor.RecibirAsync(
                CrearWebhookConResultados(
                    CrearResultadoMedio(
                        escenario.Cuenta,
                        messageIdImagen,
                        "IMAGE",
                        escenario.UrlMedia("imagen.png"),
                        "un gato"),
                    CrearResultadoTexto(
                        escenario.Cuenta,
                        $"infobip-pregunta-{Guid.NewGuid():N}",
                        "¿qué es esto?")),
                timeout.Token);

            ObservacionIaPrueba observacion = await escenario
                .EsperarSolicitudIaAsync(1, timeout.Token);
            DAOMensaje mensajeImagen = await escenario.EsperarMensajeEntradaAsync(
                messageIdImagen,
                timeout.Token);
            DAOArchivoMensaje archivo = await escenario.EsperarArchivoEntradaAsync(
                mensajeImagen.ID,
                timeout.Token);

            Assert.Equal(
                EstadoPreparacionArchivoConstante.EnMemoria,
                archivo.IDEstadoPreparacionArchivo);
            Assert.Equal(escenario.UrlMedia("imagen.png"), archivo.UbicacionArchivo);
            Assert.Equal("infobip", archivo.ProveedorAlmacenamiento);
            Assert.Empty(observacion.Almacenamientos);
            Assert.DoesNotContain(
                "contexto_ver_archivo",
                observacion.Herramientas);
            Assert.Single(observacion.Adjuntos);
            Assert.Contains(
                observacion.Entradas,
                entrada => entrada.TipoEntrada == "mensaje_entrada"
                    && entrada.Contenido == "¿qué es esto?");

            await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Texto,
                "Es un gato.",
                timeout.Token);
            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task DescargaFallida_DebeContinuarSinImagen(
        MotorBaseDatosMigracion motor)
    {
        await using EscenarioMediosPrueba escenario = await EscenarioMediosPrueba.CrearAsync(
            motor,
            new OpcionesEscenarioMedios
            {
                FallaDescarga = true,
                AccionesIa = [AccionIaPrueba.ResponderTexto("No pude ver la imagen.")]
            });
        using CancellationTokenSource timeout = new(EsperaMaxima);
        string messageIdImagen = $"infobip-imagen-{Guid.NewGuid():N}";

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookMedio(
                    escenario.Cuenta,
                    messageIdImagen,
                    "IMAGE",
                    escenario.UrlMedia("imagen.png")),
                timeout.Token);

            ObservacionIaPrueba observacion = await escenario
                .EsperarSolicitudIaAsync(1, timeout.Token);
            DAOMensaje mensajeImagen = await escenario.EsperarMensajeEntradaAsync(
                messageIdImagen,
                timeout.Token);
            DAOArchivoMensaje archivo = await escenario.EsperarArchivoEntradaAsync(
                mensajeImagen.ID,
                timeout.Token);

            Assert.Equal(
                EstadoPreparacionArchivoConstante.Fallido,
                archivo.IDEstadoPreparacionArchivo);
            Assert.Equal(3, archivo.IntentosPreparacion);
            Assert.Contains("HTTP 500", archivo.ErrorPreparacion, StringComparison.Ordinal);
            Assert.Equal(
                $"[imagen no disponible]",
                ObtenerTextoEntrada(observacion, "mensaje_entrada", mensajeImagen.ID));
            Assert.Empty(observacion.Adjuntos);
            Assert.DoesNotContain(
                observacion.Peticion.Mensajes,
                mensaje => mensaje.Contenido?.Partes?.Any(
                    parte => parte.Tipo == "image_url") == true);

            await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Texto,
                "No pude ver la imagen.",
                timeout.Token);
            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task DocumentoConMiMo_NoDebeEnviarseALaIA(
        MotorBaseDatosMigracion motor)
    {
        await using EscenarioMediosPrueba escenario = await EscenarioMediosPrueba.CrearAsync(
            motor,
            new OpcionesEscenarioMedios
            {
                TipoContenidoDescarga = "application/pdf",
                ContenidoDescarga = Encoding.UTF8.GetBytes("%PDF-1.7 documento de prueba"),
                AccionesIa = [AccionIaPrueba.ResponderTexto("Recibí el documento.")]
            });
        using CancellationTokenSource timeout = new(EsperaMaxima);
        string messageIdDocumento = $"infobip-documento-{Guid.NewGuid():N}";

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookMedio(
                    escenario.Cuenta,
                    messageIdDocumento,
                    "DOCUMENT",
                    escenario.UrlMedia("documento.pdf")),
                timeout.Token);

            ObservacionIaPrueba observacion = await escenario
                .EsperarSolicitudIaAsync(1, timeout.Token);
            DAOMensaje mensajeDocumento = await escenario.EsperarMensajeEntradaAsync(
                messageIdDocumento,
                timeout.Token);
            DAOArchivoMensaje archivo = await escenario.EsperarArchivoEntradaAsync(
                mensajeDocumento.ID,
                timeout.Token);

            Assert.Equal(EstadoPreparacionArchivoConstante.EnMemoria, archivo.IDEstadoPreparacionArchivo);
            Assert.Equal(
                $"[documento «documento.pdf» (pdf) · archivo {archivo.ID}] (no disponible para la IA)",
                ObtenerTextoEntrada(observacion, "mensaje_entrada", mensajeDocumento.ID));
            Assert.Empty(observacion.Adjuntos);
            Assert.DoesNotContain(
                observacion.Peticion.Mensajes,
                mensaje => mensaje.Contenido?.Partes?.Any(
                    parte => parte.Tipo == "document") == true);
            Assert.DoesNotContain(
                observacion.Peticion.Mensajes,
                mensaje => mensaje.Contenido?.Partes?.Any(
                    parte => parte.Tipo is "image_url" or "input_audio" or "video_url") == true);

            await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Texto,
                "Recibí el documento.",
                timeout.Token);
            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task CatalogoForma1_IADebeElegirYEnviarse(
        MotorBaseDatosMigracion motor)
    {
        await using EscenarioMediosPrueba escenario = await EscenarioMediosPrueba.CrearAsync(
            motor,
            new OpcionesEscenarioMedios
            {
                ResultadoCatalogo = CrearResultadoCatalogoComando(),
                AccionesIa =
                [
                    AccionIaPrueba.PedirComando("catalogo"),
                    AccionIaPrueba.ResponderMultimedia("foto-2", "Mira la segunda.")
                ]
            });
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    $"infobip-catalogo-{Guid.NewGuid():N}",
                    "¿me muestras el catálogo?"),
                timeout.Token);

            DAOMensaje mensajeImagen = await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Imagen,
                null,
                timeout.Token);
            PeticionHttpPrueba peticion = await escenario.EsperarPeticionAsync(
                peticionActual => peticionActual.Metodo == HttpMethod.Post
                    && peticionActual.Ruta == "/whatsapp/1/message/image",
                timeout.Token);

            using JsonDocument cuerpo = JsonDocument.Parse(peticion.Cuerpo);
            JsonElement contenido = cuerpo.RootElement.GetProperty("content");
            Assert.Equal(
                $"https://cdn.ejemplo.test/catalogo/foto-2.png",
                contenido.GetProperty("mediaUrl").GetString());
            Assert.Equal(
                "Catálogo 2026" + Environment.NewLine + "Mira la segunda.",
                contenido.GetProperty("caption").GetString());

            DAOArchivoMensaje archivo = await escenario.ObtenerArchivoSalidaAsync(
                mensajeImagen.ID,
                timeout.Token);
            Assert.Equal("catalogo/foto-2.png", archivo.UbicacionArchivo);
            Assert.Equal(NombreProveedorUrl, archivo.ProveedorAlmacenamiento);
            Assert.DoesNotContain(
                "http",
                archivo.UbicacionArchivo,
                StringComparison.OrdinalIgnoreCase);
            Assert.Equal("image/png", archivo.IDTipoContenidoArchivo);
            Assert.Equal(1, escenario.ProveedorUrl.Llamadas);

            ObservacionIaPrueba segunda = await escenario.EsperarSolicitudIaAsync(
                2,
                timeout.Token);
            Assert.Contains(
                segunda.Peticion.Mensajes,
                mensaje => ObtenerTextoSolicitud(mensaje)?.Contains(
                    "[foto-1] imagen (png)",
                    StringComparison.Ordinal) == true);
            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task CatalogoForma2_DebeEnviarseTalCual(
        MotorBaseDatosMigracion motor)
    {
        await using EscenarioMediosPrueba escenario = await EscenarioMediosPrueba.CrearAsync(
            motor,
            new OpcionesEscenarioMedios
            {
                ResultadoCatalogoForma2 = CrearRespuestaCatalogoComando(),
                AccionesIa =
                [
                    AccionIaPrueba.PedirComando("catalogo_forma2"),
                    AccionIaPrueba.NoResponder()
                ]
            });
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    $"infobip-catalogo-{Guid.NewGuid():N}",
                    "¿me envías el catálogo?"),
                timeout.Token);

            DAOMensaje mensajeTexto = await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Texto,
                "Aquí tienes el catálogo.",
                timeout.Token);
            DAOMensaje mensajeImagen = await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Imagen,
                null,
                timeout.Token);

            List<PeticionHttpPrueba> envios = await escenario.EsperarPeticionesAsync(
                peticion => peticion.Metodo == HttpMethod.Post,
                2,
                timeout.Token);
            Assert.Equal(
                [
                    "/whatsapp/1/message/text",
                    "/whatsapp/1/message/image"
                ],
                envios.Select(peticion => peticion.Ruta).ToList());
            using JsonDocument cuerpoImagen = JsonDocument.Parse(envios[1].Cuerpo);
            Assert.Equal(
                "https://cdn.ejemplo.test/catalogo/foto-1.png",
                cuerpoImagen.RootElement
                    .GetProperty("content")
                    .GetProperty("mediaUrl")
                    .GetString());

            DAOArchivoMensaje archivo = await escenario.ObtenerArchivoSalidaAsync(
                mensajeImagen.ID,
                timeout.Token);
            Assert.Equal("catalogo/foto-1.png", archivo.UbicacionArchivo);
            Assert.Equal("Aquí tienes el catálogo.", mensajeTexto.Contenido);
            Assert.Equal(2, escenario.Ia?.Solicitudes.Count);

            ObservacionIaPrueba segunda = await escenario.EsperarSolicitudIaAsync(
                2,
                timeout.Token);
            EntradaIaObservada resultado = Assert.Single(
                segunda.Entradas,
                entrada => entrada.TipoEntrada == "resultado_comando");
            Assert.Equal(
                "Envié el texto y la imagen del catálogo.",
                resultado.Contenido);
            Assert.DoesNotContain(
                "catalogo/foto-1.png",
                resultado.Contenido,
                StringComparison.Ordinal);
            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(MotoresYFallos))]
    public async Task MedioQueFalla_DebeEnviarseAlFinalOAvisar(
        MotorBaseDatosMigracion motor,
        bool fallaSiempre)
    {
        await using EscenarioMediosPrueba escenario = await EscenarioMediosPrueba.CrearAsync(
            motor,
            new OpcionesEscenarioMedios
            {
                ResultadoCatalogo = CrearResultadoCatalogoComando(),
                ProveedorUrlFallaSiempre = fallaSiempre,
                FallosProveedorUrlIniciales = fallaSiempre ? 0 : 1,
                AccionesIa =
                [
                    AccionIaPrueba.PedirComando("catalogo"),
                    AccionIaPrueba.ResponderMensajes(
                        new MensajeSalienteContexto
                        {
                            TipoMensaje = EstrategiaLecturaMultimediaMensajeSaliente.TipoMensajeMultimedia,
                            IdentificadorMultimedia = "foto-1",
                            ComentarioMultimedia = "Mira la primera.",
                            FechaMensaje = DateTime.Now
                        },
                        new MensajeSalienteContexto
                        {
                            TipoMensaje = TipoMensajeConstante.Texto,
                            Contenido = "También te dejo el texto.",
                            FechaMensaje = DateTime.Now
                        })
                ]
            });
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    $"infobip-fallo-{Guid.NewGuid():N}",
                    "¿me envías el catálogo?"),
                timeout.Token);

            await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Texto,
                "También te dejo el texto.",
                timeout.Token);

            if (fallaSiempre)
            {
                await escenario.EsperarNotificacionMultimediaFallidaAsync(timeout.Token);
                List<PeticionHttpPrueba> envios = escenario.Http.Peticiones
                    .Where(peticion => peticion.Metodo == HttpMethod.Post)
                    .ToList();
                Assert.Equal(
                    ["/whatsapp/1/message/text"],
                    envios.Select(peticion => peticion.Ruta).ToList());
                Assert.Equal(2, escenario.ProveedorUrl.Llamadas);

                DAOMensaje mensajeImagen = await escenario.EsperarMensajeSalidaAsync(
                    TipoMensajeConstante.Imagen,
                    null,
                    timeout.Token,
                    permitirFallido: true);
                DAOEnvioMensaje envio = await escenario.ObtenerEnvioAsync(
                    mensajeImagen.ID,
                    timeout.Token);
                Assert.Equal(EstadoEnvioMensajeConstante.Fallido, envio.IDEstadoEnvioMensaje);
                Assert.Equal(2, envio.Intentos);
                Assert.Contains(
                    escenario.RegistroLogger.Entradas,
                    entrada => entrada.Nivel == LogLevel.Error
                        && entrada.Mensaje.Contains(
                            "multimedia",
                            StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                DAOMensaje mensajeImagen = await escenario.EsperarMensajeSalidaAsync(
                    TipoMensajeConstante.Imagen,
                    null,
                    timeout.Token);
                List<PeticionHttpPrueba> envios = escenario.Http.Peticiones
                    .Where(peticion => peticion.Metodo == HttpMethod.Post)
                    .ToList();
                Assert.Equal(
                    [
                        "/whatsapp/1/message/text",
                        "/whatsapp/1/message/image"
                    ],
                    envios.Select(peticion => peticion.Ruta).ToList());
                Assert.Equal(2, escenario.ProveedorUrl.Llamadas);
                Assert.Equal(TipoMensajeConstante.Imagen, mensajeImagen.IDTipoMensaje);
                Assert.Empty(await escenario.ObtenerNotificacionesAsync(timeout.Token));
                escenario.RegistroLogger.AssertSinErrores();
            }
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableFact]
    public async Task MiMo_ImagenReal_DebeMencionarElRojo()
    {
        Assert.True(
            MigracionesPrueba.EstaDisponible(MotorBaseDatosMigracion.PostgreSql),
            "PostgreSQL no responde para la prueba real con MiMo.");
        string? apiKey = Environment.GetEnvironmentVariable("OPENROUTE_MENSAJERIA");
        Skip.If(
            string.IsNullOrWhiteSpace(apiKey),
            "La variable OPENROUTE_MENSAJERIA no está definida.");

        await using EscenarioMediosPrueba escenario = await EscenarioMediosPrueba.CrearAsync(
            MotorBaseDatosMigracion.PostgreSql,
            new OpcionesEscenarioMedios
            {
                UsarIaReal = true,
                ApiKeyOpenRouter = apiKey,
                ContenidoDescarga = CrearPngRojo(256, 256),
                TipoContenidoDescarga = "image/png"
            });
        using CancellationTokenSource timeout = new(TimeSpan.FromMinutes(5));
        string messageIdImagen = $"infobip-imagen-real-{Guid.NewGuid():N}";

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookMedio(
                    escenario.Cuenta,
                    messageIdImagen,
                    "IMAGE",
                    escenario.UrlMedia("cuadrado-rojo.png"),
                    "¿de qué color es?"),
                timeout.Token);

            PeticionHttpPrueba peticion = await escenario.EsperarPeticionAsync(
                peticionActual => peticionActual.Metodo == HttpMethod.Post
                    && peticionActual.Ruta == "/whatsapp/1/message/text",
                timeout.Token);

            using JsonDocument cuerpo = JsonDocument.Parse(peticion.Cuerpo);
            string respuesta = cuerpo.RootElement
                .GetProperty("content")
                .GetProperty("text")
                .GetString() ?? string.Empty;
            Assert.Contains("rojo", respuesta, StringComparison.OrdinalIgnoreCase);
            Assert.True(escenario.Http.Descargas > 0);
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    private static string ObtenerTextoEntrada(
        ObservacionIaPrueba observacion,
        string tipoEntrada,
        long idMensaje)
    {
        EntradaIaObservada entrada = Assert.Single(
            observacion.Entradas,
            entradaActual => entradaActual.TipoEntrada == tipoEntrada
                && entradaActual.IDMensaje == idMensaje);
        return entrada.Contenido ?? string.Empty;
    }

    private static DTOOpenRouterMensaje ObtenerMensajeIa(
        ObservacionIaPrueba observacion,
        string fragmento)
    {
        return Assert.Single(
            observacion.Peticion.Mensajes,
            mensaje => ObtenerTextoSolicitud(mensaje)?.Contains(
                fragmento,
                StringComparison.Ordinal) == true);
    }

    private static string? ObtenerTextoSolicitud(DTOOpenRouterMensaje mensaje)
    {
        return mensaje.Contenido?.Partes is { Count: > 0 } partes
            ? partes[0].Texto
            : mensaje.Contenido?.Texto;
    }

    private static DTOInfobipWebhook CrearWebhookTexto(
        string cuenta,
        string messageId,
        string texto)
    {
        return CrearWebhook(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = "TEXT",
                Text = texto
            });
    }

    private static DTOInfobipWebhook CrearWebhookMedio(
        string cuenta,
        string messageId,
        string tipo,
        string url,
        string? pie = null)
    {
        return CrearWebhook(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = tipo,
                Url = url,
                Caption = pie
            });
    }

    private static DTOInfobipWebhook CrearWebhook(
        string cuenta,
        string messageId,
        DTOInfobipMessage mensaje)
    {
        return CrearWebhookConResultados(CrearResultado(cuenta, messageId, mensaje));
    }

    private static DTOInfobipResult CrearResultadoTexto(
        string cuenta,
        string messageId,
        string texto)
    {
        return CrearResultado(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = "TEXT",
                Text = texto
            });
    }

    private static DTOInfobipResult CrearResultadoMedio(
        string cuenta,
        string messageId,
        string tipo,
        string url,
        string? pie = null)
    {
        return CrearResultado(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = tipo,
                Url = url,
                Caption = pie
            });
    }

    private static DTOInfobipWebhook CrearWebhookConResultados(
        params DTOInfobipResult[] resultados)
    {
        return new DTOInfobipWebhook
        {
            MessageCount = resultados.Length,
            PendingMessageCount = 0,
            Results = [.. resultados]
        };
    }

    private static DTOInfobipResult CrearResultado(
        string cuenta,
        string messageId,
        DTOInfobipMessage mensaje)
    {
        return new DTOInfobipResult
        {
            From = Remitente,
            To = cuenta,
            IntegrationType = "WHATSAPP",
            ReceivedAt = DateTime.UtcNow.ToString("O"),
            MessageId = messageId,
            Message = mensaje,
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
        };
    }

    private static ResultadoComandoContexto CrearResultadoCatalogoComando()
    {
        ResultadoMultimediaComando resultado = CrearResultadoCatalogo();
        return ResultadoComandoContexto.ExitoMultimedia(
            resultado,
            JsonSerializer.Serialize(resultado));
    }

    private static ResultadoComandoContexto CrearRespuestaCatalogoComando()
    {
        RespuestaMultimediaComando respuesta = CrearRespuestaCatalogo();
        return ResultadoComandoContexto.ExitoRespuestaMultimedia(
            respuesta,
            JsonSerializer.Serialize(respuesta));
    }

    private static ResultadoMultimediaComando CrearResultadoCatalogo()
    {
        return new ResultadoMultimediaComando
        {
            Texto = "Estos son los elementos disponibles.",
            Elementos =
            [
                CrearElementoCatalogo("foto-1", "Primera foto"),
                CrearElementoCatalogo("foto-2", "Segunda foto")
            ]
        };
    }

    private static ElementoMultimedia CrearElementoCatalogo(
        string identificador,
        string descripcion)
    {
        return new ElementoMultimedia
        {
            Identificador = identificador,
            TipoContenido = TipoContenidoMultimedia.ImagenPng,
            Referencia = new ReferenciaMultimedia
            {
                Proveedor = NombreProveedorUrl,
                Clave = $"catalogo/{identificador}.png"
            },
            NombreArchivo = $"{identificador}.png",
            TamanoBytes = 1024,
            Descripcion = descripcion,
            Pie = "Catálogo 2026"
        };
    }

    private static RespuestaMultimediaComando CrearRespuestaCatalogo()
    {
        return new RespuestaMultimediaComando
        {
            ResumenParaIA = "Envié el texto y la imagen del catálogo.",
            Mensajes =
            [
                new MensajeMultimediaComando
                {
                    Texto = "Aquí tienes el catálogo."
                },
                new MensajeMultimediaComando
                {
                    Elemento = CrearElementoCatalogo("foto-1", "Primera foto")
                }
            ]
        };
    }

    private static byte[] CrearPngRojo(int ancho, int alto)
    {
        using MemoryStream salida = new();
        salida.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        byte[] cabecera = new byte[13];
        EscribirEnteroBigEndian(cabecera, 0, ancho);
        EscribirEnteroBigEndian(cabecera, 4, alto);
        cabecera[8] = 8;
        cabecera[9] = 2;
        EscribirChunkPng(salida, "IHDR", cabecera);

        byte[] filas = new byte[alto * (1 + (ancho * 3))];
        int posicion = 0;
        for (int y = 0; y < alto; y++)
        {
            filas[posicion++] = 0;
            for (int x = 0; x < ancho; x++)
            {
                filas[posicion++] = 255;
                filas[posicion++] = 0;
                filas[posicion++] = 0;
            }
        }

        using MemoryStream comprimido = new();
        using (ZLibStream zlib = new(comprimido, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(filas);
        }

        EscribirChunkPng(salida, "IDAT", comprimido.ToArray());
        EscribirChunkPng(salida, "IEND", []);
        return salida.ToArray();
    }

    private static void EscribirChunkPng(
        Stream salida,
        string tipo,
        byte[] datos)
    {
        byte[] largo = new byte[4];
        EscribirEnteroBigEndian(largo, 0, datos.Length);
        salida.Write(largo);

        byte[] tipoBytes = Encoding.ASCII.GetBytes(tipo);
        salida.Write(tipoBytes);
        salida.Write(datos);

        byte[] crcDatos = new byte[tipoBytes.Length + datos.Length];
        Buffer.BlockCopy(tipoBytes, 0, crcDatos, 0, tipoBytes.Length);
        Buffer.BlockCopy(datos, 0, crcDatos, tipoBytes.Length, datos.Length);
        byte[] crc = new byte[4];
        EscribirEnteroBigEndian(crc, 0, (int)CalcularCrc32(crcDatos));
        salida.Write(crc);
    }

    private static void EscribirEnteroBigEndian(byte[] destino, int posicion, int valor)
    {
        destino[posicion] = (byte)(valor >> 24);
        destino[posicion + 1] = (byte)(valor >> 16);
        destino[posicion + 2] = (byte)(valor >> 8);
        destino[posicion + 3] = (byte)valor;
    }

    private static uint CalcularCrc32(byte[] datos)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte dato in datos)
        {
            crc = TablaCrc32[(crc ^ dato) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFF;
    }

    private static readonly uint[] TablaCrc32 = CrearTablaCrc32();

    private static uint[] CrearTablaCrc32()
    {
        uint[] tabla = new uint[256];
        for (uint indice = 0; indice < tabla.Length; indice++)
        {
            uint valor = indice;
            for (int bit = 0; bit < 8; bit++)
            {
                valor = (valor & 1) != 0
                    ? 0xEDB88320 ^ (valor >> 1)
                    : valor >> 1;
            }

            tabla[indice] = valor;
        }

        return tabla;
    }

    private sealed class OpcionesEscenarioMedios
    {
        public bool ConAlmacenamiento { get; init; }

        public bool FallaDescarga { get; init; }

        public byte[] ContenidoDescarga { get; init; } = [1, 2, 3, 4, 5];

        public string TipoContenidoDescarga { get; init; } = "image/png";

        public bool UsarIaReal { get; init; }

        public string? ApiKeyOpenRouter { get; init; }

        public ResultadoComandoContexto? ResultadoCatalogo { get; init; }

        public ResultadoComandoContexto? ResultadoCatalogoForma2 { get; init; }

        public int FallosProveedorUrlIniciales { get; init; }

        public bool ProveedorUrlFallaSiempre { get; init; }

        public TimeSpan TiempoInactividad { get; init; } = TimeSpan.FromMilliseconds(200);

        public IReadOnlyList<AccionIaPrueba> AccionesIa { get; init; } = [];
    }

    private enum TipoAccionIaPrueba
    {
        ResponderTexto,
        PedirComando,
        ResponderMultimedia,
        ResponderMensajes,
        NoResponder
    }

    private sealed record AccionIaPrueba(
        TipoAccionIaPrueba Tipo,
        string? CodigoComando = null,
        string? Texto = null,
        string? IdentificadorMultimedia = null,
        IReadOnlyList<MensajeSalienteContexto>? Mensajes = null)
    {
        public static AccionIaPrueba ResponderTexto(string texto)
        {
            return new AccionIaPrueba(TipoAccionIaPrueba.ResponderTexto, Texto: texto);
        }

        public static AccionIaPrueba PedirComando(string codigo)
        {
            return new AccionIaPrueba(TipoAccionIaPrueba.PedirComando, CodigoComando: codigo);
        }

        public static AccionIaPrueba ResponderMultimedia(
            string identificador,
            string? comentario = null)
        {
            return new AccionIaPrueba(
                TipoAccionIaPrueba.ResponderMultimedia,
                IdentificadorMultimedia: identificador,
                Texto: comentario);
        }

        public static AccionIaPrueba ResponderMensajes(
            params MensajeSalienteContexto[] mensajes)
        {
            return new AccionIaPrueba(
                TipoAccionIaPrueba.ResponderMensajes,
                Mensajes: mensajes);
        }

        public static AccionIaPrueba NoResponder()
        {
            return new AccionIaPrueba(TipoAccionIaPrueba.NoResponder);
        }
    }

    private sealed record EntradaIaObservada(
        long? IDMensaje,
        string Rol,
        string TipoEntrada,
        string? Contenido,
        string? ToolCallID);

    private sealed record AdjuntoObservado(
        long? IDArchivoMensaje,
        ClaseContenidoArchivoIA Clase,
        string TipoContenido,
        int Longitud);

    private sealed record ObservacionIaPrueba(
        int Iteracion,
        IReadOnlyList<EntradaIaObservada> Entradas,
        IReadOnlyList<AdjuntoObservado> Adjuntos,
        IReadOnlyList<IAlmacenamientoArchivosMensajeria> Almacenamientos,
        IReadOnlyList<string> Herramientas,
        DTOOpenRouterSolicitudChat Peticion);

    private sealed class EstadoIaPrueba
    {
        private readonly object candado = new();
        private readonly Queue<AccionIaPrueba> acciones = new();
        private readonly List<ObservacionIaPrueba> observaciones = [];

        public IReadOnlyList<ObservacionIaPrueba> Solicitudes
        {
            get
            {
                lock (candado)
                {
                    return observaciones.ToList();
                }
            }
        }

        public void Encolar(AccionIaPrueba accion)
        {
            lock (candado)
            {
                acciones.Enqueue(accion);
            }
        }

        public AccionIaPrueba? SiguienteAccion()
        {
            lock (candado)
            {
                return acciones.Count == 0 ? null : acciones.Dequeue();
            }
        }

        public void Registrar(ObservacionIaPrueba observacion)
        {
            lock (candado)
            {
                observaciones.Add(observacion);
            }
        }
    }

    private sealed class IntencionMediosPrueba : IIntencionContextoConversacionServicio
    {
        private readonly EstadoIaPrueba estado;
        private readonly ICapacidadesModeloIA capacidades;
        private readonly IEnumerable<IAlmacenamientoArchivosMensajeria> almacenamientos;
        private readonly ILectorMensajesSalientes lectorMensajesSalientes;

        public IntencionMediosPrueba(
            EstadoIaPrueba estado,
            ICapacidadesModeloIA capacidades,
            IEnumerable<IAlmacenamientoArchivosMensajeria> almacenamientos,
            ILectorMensajesSalientes lectorMensajesSalientes)
        {
            this.estado = estado;
            this.capacidades = capacidades;
            this.almacenamientos = almacenamientos;
            this.lectorMensajesSalientes = lectorMensajesSalientes;
        }

        public Task<ResultadoIntencionContexto> DecidirAsync(
            SolicitudIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            ConfiguracionMiMoOpenRouter configuracion = new(PromptAgentePrueba);
            configuracion.Capacidades.Imagen = capacidades.Imagen;
            configuracion.Capacidades.Audio = capacidades.Audio;
            configuracion.Capacidades.Video = capacidades.Video;
            configuracion.Capacidades.Documento = capacidades.Documento;
            MiMoOpenRouterAdaptador adaptador = new(
                configuracion,
                lectorMensajesSalientes,
                almacenamientos: almacenamientos);
            DTOOpenRouterSolicitudChat peticion = adaptador.CrearSolicitudDecision(
                solicitud);

            IReadOnlyList<AdjuntoEntradaIA> adjuntos =
                SeleccionAdjuntosEntradaIA.ObtenerDelTurno(
                    solicitud,
                    capacidades,
                    long.MaxValue);
            estado.Registrar(new ObservacionIaPrueba(
                solicitud.Iteracion,
                solicitud.MetadataEntradasContextoIA
                    .Select(entrada => new EntradaIaObservada(
                        entrada.IDMensaje,
                        entrada.IDRolContextoIA,
                        entrada.IDTipoEntradaContextoIA,
                        entrada.Contenido,
                        entrada.ToolCallID))
                    .ToList(),
                adjuntos
                    .Select(adjunto => new AdjuntoObservado(
                        adjunto.Archivo.IDArchivoMensaje,
                        adjunto.Clase,
                        adjunto.Archivo.TipoContenido,
                        adjunto.Archivo.Contenido?.Length ?? 0))
                    .ToList(),
                almacenamientos.ToList(),
                (peticion.Herramientas ?? [])
                    .Select(herramienta => herramienta.Funcion.Nombre)
                    .ToList(),
                peticion));

            AccionIaPrueba? accion = estado.SiguienteAccion();
            InformacionTecnicaLlamadaIAContexto informacionTecnica = new()
            {
                Proveedor = "prueba",
                Modelo = "prueba",
                Adaptador = "prueba",
                Iteracion = solicitud.Iteracion
            };

            if (accion is null || accion.Tipo == TipoAccionIaPrueba.NoResponder)
            {
                return Task.FromResult(ResultadoIntencionContexto.NoResponder(
                    informacionTecnica,
                    "{\"accion\":\"no_responder\"}"));
            }

            if (accion.Tipo == TipoAccionIaPrueba.PedirComando)
            {
                return Task.FromResult(ResultadoIntencionContexto.PedirComando(
                    informacionTecnica,
                    $"{{\"accion\":\"comando\",\"codigoComando\":\"{accion.CodigoComando}\"}}",
                    accion.CodigoComando!,
                    toolCallID: $"call-{Guid.NewGuid():N}"));
            }

            IReadOnlyList<MensajeSalienteContexto> mensajes =
                accion.Tipo switch
                {
                    TipoAccionIaPrueba.ResponderTexto =>
                    [
                        new MensajeSalienteContexto
                        {
                            TipoMensaje = TipoMensajeConstante.Texto,
                            TelefonoOrigen = solicitud.Solicitud.TelefonoDestino,
                            TelefonoDestino = solicitud.Solicitud.TelefonoOrigen,
                            Contenido = accion.Texto,
                            FechaMensaje = DateTime.Now
                        }
                    ],
                    TipoAccionIaPrueba.ResponderMultimedia =>
                    [
                        new MensajeSalienteContexto
                        {
                            TipoMensaje = EstrategiaLecturaMultimediaMensajeSaliente.TipoMensajeMultimedia,
                            IdentificadorMultimedia = accion.IdentificadorMultimedia,
                            ComentarioMultimedia = accion.Texto,
                            FechaMensaje = DateTime.Now
                        }
                    ],
                    TipoAccionIaPrueba.ResponderMensajes => accion.Mensajes ?? [],
                    _ => []
                };

            return Task.FromResult(ResultadoIntencionContexto.Responder(
                informacionTecnica,
                "{\"accion\":\"responder\"}",
                mensajes.ToArray()));
        }

        public Task<ResultadoCompactacionIntencionContexto> CompactarAsync(
            SolicitudCompactacionIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class CatalogoMediosPrueba :
        IProveedorCatalogoComandoContextoServicio
    {
        public Task<IReadOnlyList<ComandoContexto>> ObtenerAsync(
            SolicitudContextoConversacion solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<ComandoContexto>>(
            [
                new ComandoContexto
                {
                    Codigo = "catalogo",
                    Descripcion = "Devuelve el catálogo multimedia.",
                    Autorizado = true
                },
                new ComandoContexto
                {
                    Codigo = "catalogo_forma2",
                    Descripcion = "Devuelve mensajes multimedia ya armados.",
                    Autorizado = true
                }
            ]);
        }
    }

    private sealed class EstadoComandosPrueba
    {
        public ResultadoComandoContexto? ResultadoCatalogo { get; set; }

        public ResultadoComandoContexto? ResultadoCatalogoForma2 { get; set; }
    }

    private sealed class EjecutorComandosMediosPrueba :
        IEjecutorComandoContextoServicio
    {
        private readonly EstadoComandosPrueba estado;
        private readonly ConcurrentDictionary<string, ResultadoComandoContexto> resultados = new();

        public EjecutorComandosMediosPrueba(EstadoComandosPrueba estado)
        {
            this.estado = estado;
        }

        public string Proveedor => "prueba";

        public Task<ReferenciaEjecucionComandoContexto> EncolarAsync(
            SolicitudEjecutarComandoContexto solicitud,
            CancellationToken cancellationToken)
        {
            ResultadoComandoContexto resultado = solicitud.Comando.Codigo switch
            {
                "catalogo" => estado.ResultadoCatalogo
                    ?? ResultadoComandoContexto.Fallo("El catálogo no está configurado."),
                "catalogo_forma2" => estado.ResultadoCatalogoForma2
                    ?? ResultadoComandoContexto.Fallo("La respuesta multimedia no está configurada."),
                _ => ResultadoComandoContexto.Fallo(
                    $"El comando '{solicitud.Comando.Codigo}' no está soportado.")
            };
            string identificadorExterno = Guid.NewGuid().ToString("N");
            resultados[identificadorExterno] = resultado;

            return Task.FromResult(new ReferenciaEjecucionComandoContexto
            {
                Proveedor = Proveedor,
                IdentificadorExterno = identificadorExterno
            });
        }

        public Task<ConsultaEjecucionComandoContexto> ConsultarAsync(
            ReferenciaEjecucionComandoContexto referencia,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new ConsultaEjecucionComandoContexto
            {
                Estado = EstadoEjecucionComandoExternaContextoTipo.Completado
            });
        }

        public Task<ResultadoComandoContexto> EsperarResultadoAsync(
            ReferenciaEjecucionComandoContexto referencia,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(
                resultados.TryGetValue(referencia.IdentificadorExterno, out ResultadoComandoContexto? resultado)
                    ? resultado
                    : ResultadoComandoContexto.Fallo("No se encontró el resultado simulado."));
        }

        public Task AbandonarAsync(
            ReferenciaEjecucionComandoContexto referencia,
            string motivo,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class ProveedorUrlPrueba : IProveedorUrlMultimedia
    {
        private int llamadas;
        private int fallosRestantes;

        public ProveedorUrlPrueba(int fallosIniciales, bool fallaSiempre)
        {
            fallosRestantes = fallosIniciales;
            FallaSiempre = fallaSiempre;
        }

        public bool FallaSiempre { get; }

        public int Llamadas => Volatile.Read(ref llamadas);

        public Task<UrlMultimedia> ObtenerUrlAsync(
            ReferenciaMultimedia referencia,
            CancellationToken cancellationToken)
        {
            int numero = Interlocked.Increment(ref llamadas);

            if (FallaSiempre)
            {
                throw new InvalidOperationException(
                    $"Proveedor de URL simulado no disponible (llamada {numero}).");
            }

            if (Interlocked.Decrement(ref fallosRestantes) >= 0)
            {
                throw new InvalidOperationException(
                    $"Proveedor de URL simulado con fallo transitorio (llamada {numero}).");
            }

            return Task.FromResult(UrlMultimedia.Correcta(
                $"https://cdn.ejemplo.test/{referencia.Clave}",
                tamanoBytes: 1024));
        }
    }

    private sealed record PeticionHttpPrueba(
        HttpMethod Metodo,
        string Ruta,
        string Cuerpo);

    private sealed class HttpInfobipPrueba : HttpMessageHandler
    {
        private readonly ConcurrentQueue<PeticionHttpPrueba> peticiones = new();
        private readonly byte[] contenidoDescarga;
        private readonly string tipoContenidoDescarga;
        private readonly bool fallaDescarga;
        private int descargas;

        public HttpInfobipPrueba(
            byte[] contenidoDescarga,
            string tipoContenidoDescarga,
            bool fallaDescarga)
        {
            this.contenidoDescarga = contenidoDescarga;
            this.tipoContenidoDescarga = tipoContenidoDescarga;
            this.fallaDescarga = fallaDescarga;
        }

        public IReadOnlyList<PeticionHttpPrueba> Peticiones => peticiones.ToList();

        public int Descargas => Volatile.Read(ref descargas);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
            {
                Interlocked.Increment(ref descargas);

                if (fallaDescarga)
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("fallo simulado de descarga")
                    };
                }

                HttpResponseMessage descarga = new(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(contenidoDescarga)
                };
                descarga.Content.Headers.ContentType =
                    new System.Net.Http.Headers.MediaTypeHeaderValue(tipoContenidoDescarga);
                return descarga;
            }

            string cuerpo = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            peticiones.Enqueue(new PeticionHttpPrueba(
                request.Method,
                request.RequestUri?.AbsolutePath ?? string.Empty,
                cuerpo));

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$$"""
                    {
                      "to": "573163432479",
                      "messageCount": 1,
                      "messageId": "infobip-salida-{{{Guid.NewGuid():N}}}",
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

    private sealed class EscenarioMediosPrueba : IAsyncDisposable
    {
        private readonly EsquemaPruebaMensajeria esquema;
        private readonly ServiceProvider proveedor;
        private readonly string? directorioAlmacenamiento;

        private EscenarioMediosPrueba(
            EsquemaPruebaMensajeria esquema,
            string cuenta,
            ServiceProvider proveedor,
            HttpInfobipPrueba http,
            RegistroLoggerPrueba registroLogger,
            EstadoIaPrueba? ia,
            EstadoPasarelaNotificacionAdministradorPrueba pasarela,
            ProveedorUrlPrueba proveedorUrl,
            string? directorioAlmacenamiento,
            IReadOnlyList<IHostedService> hostedServices,
            byte[] contenidoDescarga)
        {
            this.esquema = esquema;
            this.proveedor = proveedor;
            this.directorioAlmacenamiento = directorioAlmacenamiento;
            Cuenta = cuenta;
            Http = http;
            RegistroLogger = registroLogger;
            Ia = ia;
            Pasarela = pasarela;
            ProveedorUrl = proveedorUrl;
            HostedServices = hostedServices;
            ContenidoDescarga = contenidoDescarga;
        }

        public string Cuenta { get; }

        public HttpInfobipPrueba Http { get; }

        public RegistroLoggerPrueba RegistroLogger { get; }

        public EstadoIaPrueba? Ia { get; }

        public EstadoPasarelaNotificacionAdministradorPrueba Pasarela { get; }

        public ProveedorUrlPrueba ProveedorUrl { get; }

        public byte[] ContenidoDescarga { get; }

        private IReadOnlyList<IHostedService> HostedServices { get; }

        public IRecepcionWebhookInfobipAPI Receptor => proveedor
            .GetRequiredService<IRecepcionWebhookInfobipAPI>();

        public string UrlMedia(string archivo)
        {
            return $"https://api.infobip.test/whatsapp/1/senders/{Cuenta}/media/{archivo}";
        }

        public string RutaAlmacenada(string ubicacion)
        {
            return Path.Combine(
                directorioAlmacenamiento!,
                ubicacion.Replace('/', Path.DirectorySeparatorChar));
        }

        public static async Task<EscenarioMediosPrueba> CrearAsync(
            MotorBaseDatosMigracion motor,
            OpcionesEscenarioMedios opciones)
        {
            string cuenta = $"cuenta_medios_{Guid.NewGuid():N}";
            EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
                motor,
                "medios",
                incluirInfobip: true);
            string? directorioAlmacenamiento = opciones.ConAlmacenamiento
                ? Path.Combine(
                    Path.GetTempPath(),
                    $"per_mensajeria_medios_{Guid.NewGuid():N}")
                : null;
            if (directorioAlmacenamiento is not null)
            {
                Directory.CreateDirectory(directorioAlmacenamiento);
            }

            HttpInfobipPrueba http = new(
                opciones.ContenidoDescarga,
                opciones.TipoContenidoDescarga,
                opciones.FallaDescarga);
            RegistroLoggerPrueba registroLogger = new();
            EstadoIaPrueba estadoIa = new();
            foreach (AccionIaPrueba accion in opciones.AccionesIa)
            {
                estadoIa.Encolar(accion);
            }

            EstadoComandosPrueba estadoComandos = new()
            {
                ResultadoCatalogo = opciones.ResultadoCatalogo,
                ResultadoCatalogoForma2 = opciones.ResultadoCatalogoForma2
            };
            EstadoPasarelaNotificacionAdministradorPrueba pasarela = new();
            ProveedorUrlPrueba proveedorUrl = new(
                opciones.FallosProveedorUrlIniciales,
                opciones.ProveedorUrlFallaSiempre);

            ServiceCollection servicios = new();
            servicios.AddLogging(builder =>
            {
                builder.SetMinimumLevel(LogLevel.Information);
                builder.AddProvider(new LoggerProviderPrueba(registroLogger));
            });
            servicios.AddSingleton(estadoIa);
            servicios.AddSingleton(estadoComandos);
            servicios.AddSingleton(pasarela);
            servicios.AgregarMensajeria(builder =>
            {
                if (motor == MotorBaseDatosMigracion.PostgreSql)
                {
                    builder.UsarPostgreSQL(esquema.ConnectionString, esquema.Esquema);
                }
                else
                {
                    builder.UsarSqlServer(esquema.ConnectionString, esquema.Esquema);
                }

                builder
                    .ConfigurarAgrupacionMensajesEntrada(
                        new ConfiguracionAgrupacionMensajesEntrada
                        {
                            TiempoInactividad = opciones.TiempoInactividad,
                            CantidadMaximaMensajesPorLote = 10
                        })
                    .ConfigurarContextoConversacion(
                        new ConfiguracionContextoConversacion
                        {
                            MaximoIteraciones = 5
                        })
                    .ConfigurarPreparacionArchivos(
                        new ConfiguracionPreparacionArchivos
                        {
                            MaximoIntentos = 3,
                            EsperaReintento = TimeSpan.FromMilliseconds(20),
                            TamanoMaximoBytes = 10 * 1024 * 1024
                        })
                    .ConfigurarMultimediaComando(
                        new ConfiguracionMultimediaComando
                        {
                            VerificarUrlAntesDeEnviar = false
                        })
                    .ConfigurarNotificacionAdministrador(
                        new ConfiguracionNotificacionAdministrador
                        {
                            MaximoIntentos = 5,
                            EsperaReintento = IntervaloSondeo,
                            IntervaloSondeo = IntervaloSondeo,
                            TamanoLote = 10
                        })
                    .AgregarProveedorUrlMultimedia(
                        NombreProveedorUrl,
                        _ => proveedorUrl,
                        predeterminado: true)
                    .AgregarWorkerOrquestador()
                    .AgregarPasarelaNotificacionAdministrador<
                        PasarelaNotificacionAdministradorPrueba>()
                    .AgregarWorkerMensajeriaInfobip(
                        new Uri("https://api.infobip.test"),
                        "api-key-prueba");

                if (directorioAlmacenamiento is not null)
                {
                    builder.AgregarAlmacenamientoArchivosDisco(directorioAlmacenamiento);
                }

                builder.ConfigurarContexto(contexto =>
                {
                    contexto
                        .UsarCatalogoComandos<CatalogoMediosPrueba>()
                        .UsarEjecutorComandos<EjecutorComandosMediosPrueba>();

                    if (opciones.UsarIaReal)
                    {
                        contexto.UsarIntencionOpenRouter(
                            opciones.ApiKeyOpenRouter
                                ?? throw new InvalidOperationException(
                                    "La prueba con IA real requiere la clave de OpenRouter."),
                            openRouter => openRouter.UsarMiMo(
                                "Eres un asistente breve. Responde en español con una frase.",
                                mimo => mimo.Temperatura = 0));
                    }
                    else
                    {
                        contexto.UsarIntencion<IntencionMediosPrueba>();
                    }
                });
            });
            servicios.AddSingleton<ICapacidadesModeloIA>(
                new ConfiguracionMiMoOpenRouter(PromptAgentePrueba).Capacidades);
            servicios
                .AddHttpClient<IInfobipWhatsAppCliente, InfobipWhatsAppCliente>()
                .ConfigurePrimaryHttpMessageHandler(() => http);
            servicios
                .AddHttpClient<ObtencionArchivoInfobip>()
                .ConfigurePrimaryHttpMessageHandler(() => http);
            ServiceProvider proveedor = servicios.BuildServiceProvider(
                new ServiceProviderOptions
                {
                    ValidateScopes = true
                });

            try
            {
                await CrearCuentaCanalAsync(proveedor, cuenta);
                List<IHostedService> hostedServices = proveedor
                    .GetServices<IHostedService>()
                    .ToList();

                return new EscenarioMediosPrueba(
                    esquema,
                    cuenta,
                    proveedor,
                    http,
                    registroLogger,
                    opciones.UsarIaReal ? null : estadoIa,
                    pasarela,
                    proveedorUrl,
                    directorioAlmacenamiento,
                    hostedServices,
                    opciones.ContenidoDescarga);
            }
            catch
            {
                await proveedor.DisposeAsync();
                await esquema.DisposeAsync();
                if (directorioAlmacenamiento is not null
                    && Directory.Exists(directorioAlmacenamiento))
                {
                    Directory.Delete(directorioAlmacenamiento, recursive: true);
                }

                throw;
            }
        }

        public async Task IniciarAsync(CancellationToken cancellationToken)
        {
            foreach (IHostedService hostedService in HostedServices)
            {
                await hostedService.StartAsync(cancellationToken);
            }
        }

        public async Task DetenerAsync()
        {
            using CancellationTokenSource apagado = new(TimeSpan.FromSeconds(10));

            for (int indice = HostedServices.Count - 1; indice >= 0; indice--)
            {
                await HostedServices[indice].StopAsync(apagado.Token);
            }
        }

        public async Task<ObservacionIaPrueba> EsperarSolicitudIaAsync(
            int cantidad,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                IReadOnlyList<ObservacionIaPrueba> solicitudes = Ia?.Solicitudes ?? [];
                if (solicitudes.Count >= cantidad)
                {
                    return solicitudes[cantidad - 1];
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<DAOMensaje> EsperarMensajeEntradaAsync(
            string messageId,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                using IServiceScope alcance = proveedor.CreateScope();
                MensajeriaContextoDB contexto = alcance.ServiceProvider
                    .GetRequiredService<MensajeriaContextoDB>();
                DAOMensaje? mensaje = await contexto.Mensajes
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        mensajeActual => mensajeActual.IDDireccionMensaje == "entrada"
                            && mensajeActual.IdentificadorExternoMensaje == messageId,
                        cancellationToken);
                DAOProcesamientoMensajeEntranteInfobip? procesamiento = mensaje is null
                    ? null
                    : await contexto.ProcesamientosMensajeEntranteInfobip
                        .AsNoTracking()
                        .SingleOrDefaultAsync(
                            procesamientoActual => procesamientoActual.IDMensaje == mensaje.ID,
                            cancellationToken);

                if (procesamiento?.IDEstado == "error")
                {
                    throw new InvalidOperationException(
                        $"El procesamiento Infobip del mensaje {messageId} terminó en error: "
                            + procesamiento.Error);
                }

                if (mensaje is not null && procesamiento?.IDEstado == "procesado")
                {
                    return mensaje;
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<DAOArchivoMensaje> EsperarArchivoEntradaAsync(
            long idMensaje,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                using IServiceScope alcance = proveedor.CreateScope();
                MensajeriaContextoDB contexto = alcance.ServiceProvider
                    .GetRequiredService<MensajeriaContextoDB>();
                DAOArchivoMensaje? archivo = await contexto.ArchivosMensaje
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        archivoActual => archivoActual.IDMensaje == idMensaje,
                        cancellationToken);

                if (archivo is not null
                    && archivo.IDEstadoPreparacionArchivo
                        != EstadoPreparacionArchivoConstante.Pendiente)
                {
                    return archivo;
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<DAOArchivoMensaje> ObtenerArchivoSalidaAsync(
            long idMensaje,
            CancellationToken cancellationToken)
        {
            using IServiceScope alcance = proveedor.CreateScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();

            return await contexto.ArchivosMensaje
                .AsNoTracking()
                .SingleAsync(
                    archivoActual => archivoActual.IDMensaje == idMensaje,
                    cancellationToken);
        }

        public async Task<DAOMensaje> EsperarMensajeSalidaAsync(
            string tipoMensaje,
            string? contenido,
            CancellationToken cancellationToken,
            bool permitirFallido = false)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                using IServiceScope alcance = proveedor.CreateScope();
                MensajeriaContextoDB contexto = alcance.ServiceProvider
                    .GetRequiredService<MensajeriaContextoDB>();
                List<DAOMensaje> mensajes = await contexto.Mensajes
                    .AsNoTracking()
                    .Where(mensajeActual => mensajeActual.IDDireccionMensaje == "salida"
                        && mensajeActual.IDTipoMensaje == tipoMensaje
                        && (contenido == null || mensajeActual.Contenido == contenido))
                    .ToListAsync(cancellationToken);

                foreach (DAOMensaje mensaje in mensajes)
                {
                    DAOEnvioMensaje? envio = await contexto.EnviosMensaje
                        .AsNoTracking()
                        .SingleOrDefaultAsync(
                            envioActual => envioActual.IDMensaje == mensaje.ID,
                            cancellationToken);

                    if (envio?.IDEstadoEnvioMensaje == EstadoEnvioMensajeConstante.Fallido)
                    {
                        if (permitirFallido)
                        {
                            return mensaje;
                        }

                        throw new InvalidOperationException(
                            $"El envío del mensaje {mensaje.ID} terminó fallido: {envio.Error}");
                    }

                    if (envio?.IDEstadoEnvioMensaje == EstadoEnvioMensajeConstante.Enviado
                        && !string.IsNullOrWhiteSpace(mensaje.IdentificadorExternoMensaje))
                    {
                        return mensaje;
                    }
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<DAOEnvioMensaje> ObtenerEnvioAsync(
            long idMensaje,
            CancellationToken cancellationToken)
        {
            using IServiceScope alcance = proveedor.CreateScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();

            return await contexto.EnviosMensaje
                .AsNoTracking()
                .SingleAsync(
                    envioActual => envioActual.IDMensaje == idMensaje,
                    cancellationToken);
        }

        public async Task<List<DAONotificacionAdministrador>> ObtenerNotificacionesAsync(
            CancellationToken cancellationToken)
        {
            using IServiceScope alcance = proveedor.CreateScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();

            return await contexto.NotificacionesAdministrador
                .AsNoTracking()
                .ToListAsync(cancellationToken);
        }

        public async Task EsperarNotificacionMultimediaFallidaAsync(
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                List<DAONotificacionAdministrador> notificaciones =
                    await ObtenerNotificacionesAsync(cancellationToken);
                if (notificaciones.Any(notificacion =>
                    notificacion.IDTipoNotificacionAdministrador
                        == TipoNotificacionAdministradorConstante.EnvioMultimediaFallido))
                {
                    return;
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<PeticionHttpPrueba> EsperarPeticionAsync(
            Func<PeticionHttpPrueba, bool> predicado,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                PeticionHttpPrueba? peticion = Http.Peticiones
                    .FirstOrDefault(predicado);
                if (peticion is not null)
                {
                    return peticion;
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<List<PeticionHttpPrueba>> EsperarPeticionesAsync(
            Func<PeticionHttpPrueba, bool> predicado,
            int cantidad,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                List<PeticionHttpPrueba> peticiones = Http.Peticiones
                    .Where(predicado)
                    .ToList();
                if (peticiones.Count >= cantidad)
                {
                    return peticiones;
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await proveedor.DisposeAsync();
            await esquema.DisposeAsync();

            if (directorioAlmacenamiento is not null
                && Directory.Exists(directorioAlmacenamiento))
            {
                Directory.Delete(directorioAlmacenamiento, recursive: true);
            }
        }

        private static async Task CrearCuentaCanalAsync(
            IServiceProvider proveedor,
            string cuenta)
        {
            using IServiceScope alcance = proveedor.CreateScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DAOCanalComunicacion canal = await contexto.CanalesComunicacion
                .SingleAsync(actual => actual.Canal == "whatsapp");
            contexto.CuentasCanal.Add(new DAOCuentaCanal
            {
                IDCanalComunicacion = canal.ID,
                Cuenta = cuenta,
                Descripcion = cuenta,
                Activa = true
            });
            await contexto.SaveChangesAsync();
        }
    }
}
