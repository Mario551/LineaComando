using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using BuilderTest.Infraestructura;
using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.EnvioVentana;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.Infobip.DTO;
using PER.Mensajeria.Servicio.Orquestador;

namespace BuilderTest;

/// <summary>
/// Pruebas E2E de la fase 6 con Infobip simulado y un <see cref="TimeProvider"/>
/// falso: la ventana de 24 h se mueve sin esperas reales, el worker de salida
/// decide entre bloquear, enviar la plantilla o enviar el mensaje normal.
/// </summary>
public class IntegracionVentanaWhatsAppTest
{
    private const string Remitente = "573001112233";
    private const string NombreCliente = "Mario";

    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan IntervaloSondeo = TimeSpan.FromMilliseconds(100);
    private static readonly TimeZoneInfo ZonaLocalPrueba =
        TimeZoneInfo.CreateCustomTimeZone(
            "UTC-05-ventana",
            TimeSpan.FromHours(-5),
            "UTC-05 de la ventana",
            "UTC-05 de la ventana");

    public static IEnumerable<object[]> Motores
    {
        get
        {
            yield return [MotorBaseDatosMigracion.PostgreSql];
            yield return [MotorBaseDatosMigracion.SqlServer];
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Envio25hDespues_SinPlantilla_DebeBloquearse(
        MotorBaseDatosMigracion motor)
    {
        DateTimeOffset ahora = DateTimeOffset.UtcNow;
        DateTimeOffset marcaEntrante = ahora.AddHours(-25);
        await using EscenarioVentanaWhatsAppPrueba escenario =
            await EscenarioVentanaWhatsAppPrueba.CrearAsync(
                motor,
                ahora,
                marcaEntrante);
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            ResultadoRegistrarMensajeSalida salida = await escenario.RegistrarSalidaAsync(
                TipoMensajeConstante.Texto,
                "mensaje proactivo fuera de la ventana");
            await escenario.IniciarAsync(timeout.Token);

            DAOEnvioMensaje envio = await escenario.EsperarEstadoEnvioAsync(
                salida.IDEnvioMensaje,
                EstadoEnvioMensajeConstante.BloqueadoVentana,
                timeout.Token);
            NotificacionAdministrador notificacion = await escenario
                .EsperarNotificacionPasarelaAsync(
                    TipoNotificacionAdministradorConstante.EnvioBloqueadoVentana,
                    timeout.Token);

            Assert.Equal(salida.IDMensaje, notificacion.IDMensaje);
            Assert.Equal(escenario.IDConversacion, notificacion.IDConversacion);
            Assert.Equal(
                EstadoEnvioMensajeConstante.BloqueadoVentana,
                envio.IDEstadoEnvioMensaje);
            Assert.Null(envio.FechaEnviado);
            Assert.Contains(
                "ventana de 24 h",
                envio.Error,
                StringComparison.OrdinalIgnoreCase);
            Assert.Empty(escenario.Http.Peticiones);
            Assert.Empty(escenario.Http.Envios);
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Envio25hDespues_ConPlantilla_InfobipDebeRecibirTemplate(
        MotorBaseDatosMigracion motor)
    {
        DateTimeOffset ahora = DateTimeOffset.UtcNow;
        DateTimeOffset marcaEntrante = ahora.AddHours(-25);
        await using EscenarioVentanaWhatsAppPrueba escenario =
            await EscenarioVentanaWhatsAppPrueba.CrearAsync(
                motor,
                ahora,
                marcaEntrante,
                CrearPlantillaPrueba());
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            ResultadoRegistrarMensajeSalida salida = await escenario.RegistrarSalidaAsync(
                TipoMensajeConstante.Texto,
                "respuesta fuera de la ventana");
            await escenario.IniciarAsync(timeout.Token);

            PeticionHttpInfobipPrueba peticion = await escenario.EsperarPeticionAsync(
                peticionActual => peticionActual.Ruta == "/whatsapp/1/message/template",
                timeout.Token);
            DAOEnvioMensaje envio = await escenario.EsperarEstadoEnvioAsync(
                salida.IDEnvioMensaje,
                EstadoEnvioMensajeConstante.Enviado,
                timeout.Token);

            Assert.Equal(EstadoEnvioMensajeConstante.Enviado, envio.IDEstadoEnvioMensaje);
            Assert.False(string.IsNullOrWhiteSpace(envio.FechaEnviado?.ToString()));

            using JsonDocument cuerpo = JsonDocument.Parse(peticion.Cuerpo);
            JsonElement mensajes = cuerpo.RootElement.GetProperty("messages");
            Assert.Equal(1, mensajes.GetArrayLength());
            JsonElement mensaje = mensajes[0];
            Assert.Equal(escenario.Cuenta, mensaje.GetProperty("from").GetString());
            Assert.Equal(Remitente, mensaje.GetProperty("to").GetString());
            Assert.Equal(
                salida.IDEnvioMensaje.ToString(),
                mensaje.GetProperty("callbackData").GetString());

            JsonElement contenido = mensaje.GetProperty("content");
            Assert.Equal(
                "test_whatsapp_template_es",
                contenido.GetProperty("templateName").GetString());
            Assert.Equal("es", contenido.GetProperty("language").GetString());
            Assert.Equal(
                new[] { NombreCliente },
                contenido
                    .GetProperty("templateData")
                    .GetProperty("body")
                    .GetProperty("placeholders")
                    .EnumerateArray()
                    .Select(placeholder => placeholder.GetString())
                    .ToArray());
            Assert.DoesNotContain(
                escenario.Http.Peticiones,
                peticionActual => peticionActual.Ruta == "/whatsapp/1/message/text");
            Assert.Empty(await escenario.ObtenerNotificacionesAsync(timeout.Token));
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Envio23hDespues_DebeEnviarseNormal(
        MotorBaseDatosMigracion motor)
    {
        DateTimeOffset ahora = DateTimeOffset.UtcNow;
        DateTimeOffset marcaEntrante = ahora.AddHours(-23);
        await using EscenarioVentanaWhatsAppPrueba escenario =
            await EscenarioVentanaWhatsAppPrueba.CrearAsync(
                motor,
                ahora,
                marcaEntrante);
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            ResultadoRegistrarMensajeSalida salida = await escenario.RegistrarSalidaAsync(
                TipoMensajeConstante.Texto,
                "respuesta dentro de la ventana");
            await escenario.IniciarAsync(timeout.Token);

            PeticionHttpInfobipPrueba peticion = await escenario.EsperarPeticionAsync(
                peticionActual => peticionActual.Ruta == "/whatsapp/1/message/text",
                timeout.Token);
            DAOEnvioMensaje envio = await escenario.EsperarEstadoEnvioAsync(
                salida.IDEnvioMensaje,
                EstadoEnvioMensajeConstante.Enviado,
                timeout.Token);

            using JsonDocument cuerpo = JsonDocument.Parse(peticion.Cuerpo);
            Assert.Equal(
                "respuesta dentro de la ventana",
                cuerpo.RootElement
                    .GetProperty("content")
                    .GetProperty("text")
                    .GetString());
            Assert.Equal(EstadoEnvioMensajeConstante.Enviado, envio.IDEstadoEnvioMensaje);
            Assert.Null(envio.Error);
            Assert.DoesNotContain(
                escenario.Http.Peticiones,
                peticionActual => peticionActual.Ruta == "/whatsapp/1/message/template");
            Assert.Empty(await escenario.ObtenerNotificacionesAsync(timeout.Token));
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task BotonesFueraDeVentana_ConPlantilla_SoloUnaPlantilla(
        MotorBaseDatosMigracion motor)
    {
        DateTimeOffset ahora = DateTimeOffset.UtcNow;
        DateTimeOffset marcaEntrante = ahora.AddHours(-25);
        await using EscenarioVentanaWhatsAppPrueba escenario =
            await EscenarioVentanaWhatsAppPrueba.CrearAsync(
                motor,
                ahora,
                marcaEntrante,
                CrearPlantillaPrueba());
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            ResultadoRegistrarMensajeSalida primero = await escenario.RegistrarSalidaAsync(
                TipoMensajeConstante.Texto,
                "primera respuesta fuera de la ventana");
            ResultadoRegistrarMensajeSalida segundo = await escenario.RegistrarSalidaAsync(
                TipoMensajeConstante.Botones,
                "¿Confirmas la cita?",
                new InteractivoRegistrarMensajeSalida
                {
                    Encabezado = "Cita",
                    Pie = "Pie",
                    TextoBoton = "Abrir"
                },
                [
                    new OpcionRegistrarMensajeSalida
                    {
                        Orden = 1,
                        Identificador = "si",
                        Titulo = "Sí"
                    },
                    new OpcionRegistrarMensajeSalida
                    {
                        Orden = 2,
                        Identificador = "no",
                        Titulo = "No"
                    }
                ]);
            await escenario.IniciarAsync(timeout.Token);

            await escenario.EsperarEstadoEnvioAsync(
                primero.IDEnvioMensaje,
                EstadoEnvioMensajeConstante.Enviado,
                timeout.Token);
            await escenario.EsperarEstadoEnvioAsync(
                segundo.IDEnvioMensaje,
                EstadoEnvioMensajeConstante.BloqueadoVentana,
                timeout.Token);
            NotificacionAdministrador notificacion = await escenario
                .EsperarNotificacionPasarelaAsync(
                    TipoNotificacionAdministradorConstante.EnvioBloqueadoVentana,
                    timeout.Token);

            Assert.Equal(segundo.IDMensaje, notificacion.IDMensaje);
            PeticionHttpInfobipPrueba plantilla = Assert.Single(
                escenario.Http.Peticiones,
                peticionActual => peticionActual.Ruta == "/whatsapp/1/message/template");
            using JsonDocument cuerpo = JsonDocument.Parse(plantilla.Cuerpo);
            Assert.Equal(
                primero.IDEnvioMensaje.ToString(),
                cuerpo.RootElement
                    .GetProperty("messages")[0]
                    .GetProperty("callbackData")
                    .GetString());
            Assert.DoesNotContain(
                escenario.Http.Peticiones,
                peticionActual => peticionActual.Ruta == "/whatsapp/1/message/text");
            Assert.DoesNotContain(
                escenario.Http.Peticiones,
                peticionActual => peticionActual.Ruta
                    == "/whatsapp/1/message/interactive/buttons");

            List<DAONotificacionAdministrador> notificaciones =
                await escenario.ObtenerNotificacionesAsync(timeout.Token);
            DAONotificacionAdministrador bloqueo = Assert.Single(notificaciones);
            Assert.Equal(
                TipoNotificacionAdministradorConstante.EnvioBloqueadoVentana,
                bloqueo.IDTipoNotificacionAdministrador);
            Assert.Equal(segundo.IDMensaje, bloqueo.IDMensaje);
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task PlantillaRechazada_SiguienteMensajeDebeVolverAIntentarla(
        MotorBaseDatosMigracion motor)
    {
        DateTimeOffset ahora = DateTimeOffset.UtcNow;
        DateTimeOffset marcaEntrante = ahora.AddHours(-25);
        await using EscenarioVentanaWhatsAppPrueba escenario =
            await EscenarioVentanaWhatsAppPrueba.CrearAsync(
                motor,
                ahora,
                marcaEntrante,
                CrearPlantillaPrueba());
        escenario.Http.PlantillasARechazar = 1;
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            ResultadoRegistrarMensajeSalida primero = await escenario.RegistrarSalidaAsync(
                TipoMensajeConstante.Texto,
                "primera respuesta fuera de la ventana");
            ResultadoRegistrarMensajeSalida segundo = await escenario.RegistrarSalidaAsync(
                TipoMensajeConstante.Texto,
                "segunda respuesta fuera de la ventana");
            await escenario.IniciarAsync(timeout.Token);

            await escenario.EsperarEstadoEnvioAsync(
                primero.IDEnvioMensaje,
                EstadoEnvioMensajeConstante.Fallido,
                timeout.Token);
            await escenario.EsperarEstadoEnvioAsync(
                segundo.IDEnvioMensaje,
                EstadoEnvioMensajeConstante.Enviado,
                timeout.Token);

            Assert.Equal(
                2,
                escenario.Http.Peticiones.Count(
                    peticionActual => peticionActual.Ruta == "/whatsapp/1/message/template"));
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task ClienteEscribeTrasPlantilla_DebeReabrirVentana(
        MotorBaseDatosMigracion motor)
    {
        DateTimeOffset ahora = DateTimeOffset.UtcNow;
        DateTimeOffset marcaEntrante = ahora.AddHours(-25);
        await using EscenarioVentanaWhatsAppPrueba escenario =
            await EscenarioVentanaWhatsAppPrueba.CrearAsync(
                motor,
                ahora,
                marcaEntrante,
                CrearPlantillaPrueba(),
                "Claro, te ayudo con la cita.");
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            ResultadoRegistrarMensajeSalida plantilla = await escenario.RegistrarSalidaAsync(
                TipoMensajeConstante.Texto,
                "plantilla que reabre la conversación");
            await escenario.IniciarAsync(timeout.Token);
            await escenario.EsperarPeticionAsync(
                peticionActual => peticionActual.Ruta == "/whatsapp/1/message/template",
                timeout.Token);
            await escenario.EsperarEstadoEnvioAsync(
                plantilla.IDEnvioMensaje,
                EstadoEnvioMensajeConstante.Enviado,
                timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    $"infobip-cliente-tras-plantilla-{Guid.NewGuid():N}",
                    "Sí, quiero confirmar la cita",
                    ahora),
                timeout.Token);

            PeticionHttpInfobipPrueba respuesta = await escenario.EsperarPeticionAsync(
                peticionActual => peticionActual.Ruta == "/whatsapp/1/message/text",
                timeout.Token);
            DAOMensaje mensaje = await escenario.EsperarMensajeSalidaAsync(
                "Claro, te ayudo con la cita.",
                timeout.Token);
            DAOEnvioMensaje envioPendiente = await escenario.ObtenerEnvioAsync(
                mensaje.ID,
                timeout.Token);
            // La petición HTTP se registra antes de que el worker confirme el
            // resultado; el estado del envío puede seguir siendo "pendiente"
            // cuando el mensaje ya está persistido.
            DAOEnvioMensaje envio = await escenario.EsperarEstadoEnvioAsync(
                envioPendiente.ID,
                EstadoEnvioMensajeConstante.Enviado,
                timeout.Token);

            using JsonDocument cuerpo = JsonDocument.Parse(respuesta.Cuerpo);
            Assert.Equal(
                "Claro, te ayudo con la cita.",
                cuerpo.RootElement
                    .GetProperty("content")
                    .GetProperty("text")
                    .GetString());
            Assert.Equal(EstadoEnvioMensajeConstante.Enviado, envio.IDEstadoEnvioMensaje);
            Assert.Single(
                escenario.Http.Peticiones,
                peticionActual => peticionActual.Ruta == "/whatsapp/1/message/template");
            Assert.Empty(await escenario.ObtenerNotificacionesAsync(timeout.Token));
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    private static ConfiguracionPlantillaFueraDeVentana CrearPlantillaPrueba()
    {
        return new ConfiguracionPlantillaFueraDeVentana
        {
            NombrePlantilla = "test_whatsapp_template_es",
            Idioma = "es",
            Marcadores = contexto =>
                [contexto.NombreParticipante ?? NombreCliente]
        };
    }

    private static DTOInfobipWebhook CrearWebhookTexto(
        string cuenta,
        string messageId,
        string texto,
        DateTimeOffset recibidoEn)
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
                    ReceivedAt = recibidoEn.UtcDateTime.ToString("O"),
                    MessageId = messageId,
                    Message = new DTOInfobipMessage
                    {
                        Type = "TEXT",
                        Text = texto
                    },
                    Contact = new DTOInfobipContactProfile
                    {
                        Name = NombreCliente,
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

    private sealed class EstadoIaVentanaPrueba
    {
        private readonly object candado = new();
        private readonly Queue<string> respuestas = new();

        public void AgregarRespuesta(string? contenido)
        {
            lock (candado)
            {
                respuestas.Enqueue(contenido ?? string.Empty);
            }
        }

        public string? SiguienteRespuesta()
        {
            lock (candado)
            {
                return respuestas.Count == 0 ? null : respuestas.Dequeue();
            }
        }
    }

    private sealed class IntencionVentanaPrueba : IIntencionContextoConversacionServicio
    {
        private readonly EstadoIaVentanaPrueba estado;

        public IntencionVentanaPrueba(EstadoIaVentanaPrueba estado)
        {
            this.estado = estado;
        }

        public Task<ResultadoIntencionContexto> DecidirAsync(
            SolicitudIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            string? respuesta = estado.SiguienteRespuesta();
            InformacionTecnicaLlamadaIAContexto informacionTecnica = new()
            {
                Proveedor = "prueba",
                Modelo = "prueba",
                Adaptador = "prueba",
                Iteracion = solicitud.Iteracion
            };

            if (respuesta is null)
            {
                return Task.FromResult(ResultadoIntencionContexto.NoResponder(
                    informacionTecnica,
                    "{\"accion\":\"no_responder\"}"));
            }

            return Task.FromResult(ResultadoIntencionContexto.Responder(
                informacionTecnica,
                "{\"accion\":\"responder\"}",
                [
                    new MensajeSalienteContexto
                    {
                        TipoMensaje = TipoMensajeConstante.Texto,
                        TelefonoOrigen = solicitud.Solicitud.TelefonoDestino,
                        TelefonoDestino = solicitud.Solicitud.TelefonoOrigen,
                        Contenido = respuesta,
                        FechaMensaje = DateTime.Now
                    }
                ]));
        }

        public Task<ResultadoCompactacionIntencionContexto> CompactarAsync(
            SolicitudCompactacionIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class CatalogoSinComandosVentanaPrueba :
        IProveedorCatalogoComandoContextoServicio
    {
        public Task<IReadOnlyList<ComandoContexto>> ObtenerAsync(
            SolicitudContextoConversacion solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<ComandoContexto>>([]);
        }
    }

    private sealed class EjecutorSinComandosVentanaPrueba :
        IEjecutorComandoContextoServicio
    {
        public string Proveedor => "prueba";

        public Task<ReferenciaEjecucionComandoContexto> EncolarAsync(
            SolicitudEjecutarComandoContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<ConsultaEjecucionComandoContexto> ConsultarAsync(
            ReferenciaEjecucionComandoContexto referencia,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<Resultado<IResultadoComandoContexto>> EsperarResultadoAsync(
            ReferenciaEjecucionComandoContexto referencia,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task AbandonarAsync(
            ReferenciaEjecucionComandoContexto referencia,
            string motivo,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class EscenarioVentanaWhatsAppPrueba : IAsyncDisposable
    {
        private readonly EsquemaPruebaMensajeria esquema;
        private readonly ServiceProvider proveedor;
        private readonly IReadOnlyList<IHostedService> hostedServices;

        private EscenarioVentanaWhatsAppPrueba(
            EsquemaPruebaMensajeria esquema,
            string cuenta,
            ServiceProvider proveedor,
            HttpInfobipPrueba http,
            TimeProviderPrueba reloj,
            EstadoPasarelaNotificacionAdministradorPrueba pasarela,
            IReadOnlyList<IHostedService> hostedServices,
            long idConversacion,
            long idLineaConversacion)
        {
            this.esquema = esquema;
            this.proveedor = proveedor;
            this.hostedServices = hostedServices;
            Cuenta = cuenta;
            Http = http;
            Reloj = reloj;
            Pasarela = pasarela;
            IDConversacion = idConversacion;
            IDLineaConversacion = idLineaConversacion;
        }

        public string Cuenta { get; }

        public HttpInfobipPrueba Http { get; }

        public TimeProviderPrueba Reloj { get; }

        public EstadoPasarelaNotificacionAdministradorPrueba Pasarela { get; }

        public long IDConversacion { get; }

        public long IDLineaConversacion { get; }

        public IRecepcionWebhookInfobipAPI Receptor => proveedor
            .GetRequiredService<IRecepcionWebhookInfobipAPI>();

        public static async Task<EscenarioVentanaWhatsAppPrueba> CrearAsync(
            MotorBaseDatosMigracion motor,
            DateTimeOffset ahora,
            DateTimeOffset marcaEntrante,
            ConfiguracionPlantillaFueraDeVentana? configuracionPlantilla = null,
            params string[] respuestasIa)
        {
            string cuenta = $"cuenta_ventana_whatsapp_{Guid.NewGuid():N}";
            EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
                motor,
                "ventana_whatsapp",
                incluirInfobip: true);
            HttpInfobipPrueba http = new();
            TimeProviderPrueba reloj = new(ahora, ZonaLocalPrueba);
            EstadoPasarelaNotificacionAdministradorPrueba pasarela = new();
            EstadoIaVentanaPrueba ia = new();
            foreach (string respuesta in respuestasIa)
            {
                ia.AgregarRespuesta(respuesta);
            }

            ServiceCollection servicios = new();
            servicios.AddLogging(builder =>
            {
                builder.SetMinimumLevel(LogLevel.Information);
                builder.AddProvider(new LoggerProviderPrueba(new RegistroLoggerPrueba()));
            });
            servicios.AddSingleton(ia);
            servicios.AddSingleton(pasarela);
            servicios.AddSingleton<TimeProvider>(reloj);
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
                            TiempoInactividad = IntervaloSondeo,
                            CantidadMaximaMensajesPorLote = 10
                        })
                    .ConfigurarNotificacionAdministrador(
                        new ConfiguracionNotificacionAdministrador
                        {
                            MaximoIntentos = 5,
                            EsperaReintento = IntervaloSondeo,
                            IntervaloSondeo = IntervaloSondeo,
                            TamanoLote = 10
                        })
                    .ConfigurarContexto(contexto => contexto
                        .UsarCatalogoComandos<CatalogoSinComandosVentanaPrueba>()
                        .UsarEjecutorComandos<EjecutorSinComandosVentanaPrueba>()
                        .UsarIntencion<IntencionVentanaPrueba>())
                    .AgregarWorkerOrquestador()
                    .AgregarPasarelaNotificacionAdministrador<
                        PasarelaNotificacionAdministradorPrueba>()
                    .AgregarWorkerMensajeriaInfobip(
                        new Uri("https://api.infobip.test"),
                        "api-key-prueba");

                if (configuracionPlantilla is not null)
                {
                    builder.ConfigurarPlantillaFueraDeVentana(configuracionPlantilla);
                }
            });
            servicios
                .AddHttpClient<IInfobipWhatsAppCliente, InfobipWhatsAppCliente>()
                .ConfigurePrimaryHttpMessageHandler(() => http);
            ServiceProvider proveedor = servicios.BuildServiceProvider(
                new ServiceProviderOptions
                {
                    ValidateScopes = true
                });

            try
            {
                (long idConversacion, long idLineaConversacion) =
                    await SembrarConversacionAsync(
                        proveedor,
                        cuenta,
                        marcaEntrante);
                List<IHostedService> hostedServices = proveedor
                    .GetServices<IHostedService>()
                    .ToList();

                return new EscenarioVentanaWhatsAppPrueba(
                    esquema,
                    cuenta,
                    proveedor,
                    http,
                    reloj,
                    pasarela,
                    hostedServices,
                    idConversacion,
                    idLineaConversacion);
            }
            catch
            {
                await proveedor.DisposeAsync();
                await esquema.DisposeAsync();
                throw;
            }
        }

        public async Task<ResultadoRegistrarMensajeSalida> RegistrarSalidaAsync(
            string tipoMensaje,
            string contenido,
            InteractivoRegistrarMensajeSalida? interactivo = null,
            List<OpcionRegistrarMensajeSalida>? opciones = null)
        {
            await using AsyncServiceScope alcance = proveedor.CreateAsyncScope();
            IRegistrarMensajeSalidaAplicacion registrar = alcance.ServiceProvider
                .GetRequiredService<IRegistrarMensajeSalidaAplicacion>();

            return await registrar.EjecutarAsync(
                new SolicitudRegistrarMensajeSalida
                {
                    IDConversacion = IDConversacion,
                    IDLineaConversacion = IDLineaConversacion,
                    TipoMensaje = tipoMensaje,
                    TelefonoOrigen = Cuenta,
                    TelefonoDestino = Remitente,
                    Contenido = contenido,
                    FechaMensaje = DateTime.Now,
                    Interactivo = interactivo,
                    Opciones = opciones ?? []
                },
                CancellationToken.None);
        }

        public async Task IniciarAsync(CancellationToken cancellationToken)
        {
            foreach (IHostedService hostedService in hostedServices)
            {
                await hostedService.StartAsync(cancellationToken);
            }
        }

        public async Task DetenerAsync()
        {
            using CancellationTokenSource apagado = new(TimeSpan.FromSeconds(10));

            for (int indice = hostedServices.Count - 1; indice >= 0; indice--)
            {
                await hostedServices[indice].StopAsync(apagado.Token);
            }
        }

        public async Task<DAOEnvioMensaje> EsperarEstadoEnvioAsync(
            long idEnvioMensaje,
            string estado,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                DAOEnvioMensaje envio = await ObtenerEnvioPorIdAsync(
                    idEnvioMensaje,
                    cancellationToken);

                if (envio.IDEstadoEnvioMensaje == EstadoEnvioMensajeConstante.Fallido
                    && estado != EstadoEnvioMensajeConstante.Fallido)
                {
                    throw new InvalidOperationException(
                        $"El envío {idEnvioMensaje} terminó fallido: {envio.Error}");
                }

                if (envio.IDEstadoEnvioMensaje == estado)
                {
                    return envio;
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<DAOEnvioMensaje> ObtenerEnvioAsync(
            long idMensaje,
            CancellationToken cancellationToken)
        {
            await using AsyncServiceScope alcance = proveedor.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();

            return await contexto.EnviosMensaje
                .AsNoTracking()
                .SingleAsync(
                    envioActual => envioActual.IDMensaje == idMensaje,
                    cancellationToken);
        }

        public async Task<DAOMensaje> EsperarMensajeSalidaAsync(
            string contenido,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await using AsyncServiceScope alcance = proveedor.CreateAsyncScope();
                MensajeriaContextoDB contexto = alcance.ServiceProvider
                    .GetRequiredService<MensajeriaContextoDB>();
                DAOMensaje? mensaje = await contexto.Mensajes
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        mensajeActual => mensajeActual.IDDireccionMensaje
                            == DireccionMensajeConstante.Salida
                            && mensajeActual.Contenido == contenido,
                        cancellationToken);

                if (mensaje is not null)
                {
                    return mensaje;
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<PeticionHttpInfobipPrueba> EsperarPeticionAsync(
            Func<PeticionHttpInfobipPrueba, bool> predicado,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                PeticionHttpInfobipPrueba? peticion = Http.Peticiones
                    .FirstOrDefault(predicado);
                if (peticion is not null)
                {
                    return peticion;
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<NotificacionAdministrador> EsperarNotificacionPasarelaAsync(
            string tipo,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                NotificacionAdministrador? notificacion = Pasarela.Recibidas
                    .FirstOrDefault(recibida => recibida.Tipo == tipo);
                if (notificacion is not null)
                {
                    return notificacion;
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<List<DAONotificacionAdministrador>> ObtenerNotificacionesAsync(
            CancellationToken cancellationToken)
        {
            await using AsyncServiceScope alcance = proveedor.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();

            return await contexto.NotificacionesAdministrador
                .AsNoTracking()
                .ToListAsync(cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await proveedor.DisposeAsync();
            await esquema.DisposeAsync();
        }

        private async Task<DAOEnvioMensaje> ObtenerEnvioPorIdAsync(
            long idEnvioMensaje,
            CancellationToken cancellationToken)
        {
            await using AsyncServiceScope alcance = proveedor.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();

            return await contexto.EnviosMensaje
                .AsNoTracking()
                .SingleAsync(
                    envioActual => envioActual.ID == idEnvioMensaje,
                    cancellationToken);
        }

        private static async Task<(long IDConversacion, long IDLineaConversacion)>
            SembrarConversacionAsync(
                ServiceProvider proveedor,
                string cuenta,
                DateTimeOffset marcaEntrante)
        {
            await using AsyncServiceScope alcance = proveedor.CreateAsyncScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DateTime fecha = DateTime.Now;
            DAOCanalComunicacion canal = await contexto.CanalesComunicacion
                .SingleAsync(canalActual => canalActual.Canal == "whatsapp");

            DAOCuentaCanal cuentaCanal = new()
            {
                IDCanalComunicacion = canal.ID,
                Cuenta = cuenta,
                Descripcion = "Cuenta de prueba",
                Activa = true
            };
            contexto.CuentasCanal.Add(cuentaCanal);
            await contexto.SaveChangesAsync();

            DAOParticipanteConversacion participante = new()
            {
                IDTipoParticipanteConversacion = "telefono",
                IdentificadorParticipante = Remitente
            };
            contexto.ParticipantesConversacion.Add(participante);
            await contexto.SaveChangesAsync();

            DAOConversacion conversacion = new()
            {
                IDCuentaCanal = cuentaCanal.ID,
                FechaCreacion = fecha,
                FechaActualizacion = fecha
            };
            contexto.Conversaciones.Add(conversacion);
            await contexto.SaveChangesAsync();

            contexto.ConversacionesParticipantes.Add(new DAOConversacionParticipante
            {
                IDConversacion = conversacion.ID,
                IDParticipanteConversacion = participante.ID,
                FechaUnion = fecha,
                Activo = true
            });

            DAOLineaConversacion linea = new()
            {
                IDConversacion = conversacion.ID,
                FechaInicio = fecha,
                FechaUltimaActividad = fecha,
                Activa = true
            };
            contexto.LineasConversacion.Add(linea);
            await contexto.SaveChangesAsync();

            contexto.Mensajes.Add(new DAOMensaje
            {
                IDLineaConversacion = linea.ID,
                IDTipoMensaje = TipoMensajeConstante.Texto,
                IDDireccionMensaje = DireccionMensajeConstante.Entrada,
                TelefonoOrigen = Remitente,
                TelefonoDestino = cuenta,
                Contenido = "mensaje entrante del cliente",
                FechaMensaje = DateTime.SpecifyKind(
                    TimeZoneInfo.ConvertTime(marcaEntrante, ZonaLocalPrueba).DateTime,
                    DateTimeKind.Unspecified),
                FechaCreacion = fecha,
                FechaActualizacion = fecha
            });
            await contexto.SaveChangesAsync();

            return (conversacion.ID, linea.ID);
        }
    }

    private sealed record PeticionHttpInfobipPrueba(
        HttpMethod Metodo,
        string Ruta,
        string Cuerpo);

    private sealed class HttpInfobipPrueba : HttpMessageHandler
    {
        private readonly ConcurrentQueue<PeticionHttpInfobipPrueba> peticiones = new();
        private readonly ConcurrentQueue<PeticionHttpInfobipPrueba> envios = new();

        public IReadOnlyList<PeticionHttpInfobipPrueba> Peticiones => peticiones.ToList();

        /// <summary>Solo las peticiones POST de envío, sin descargas.</summary>
        public IReadOnlyList<PeticionHttpInfobipPrueba> Envios => envios.ToList();

        public int PlantillasARechazar;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string cuerpo = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            PeticionHttpInfobipPrueba peticion = new(
                request.Method,
                request.RequestUri?.AbsolutePath ?? string.Empty,
                cuerpo);
            peticiones.Enqueue(peticion);

            if (request.Method == HttpMethod.Post)
            {
                envios.Enqueue(peticion);
            }

            if (peticion.Ruta == "/whatsapp/1/message/template"
                && Interlocked.Decrement(ref PlantillasARechazar) >= 0)
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent(
                        """{"requestError":{"serviceException":{"messageId":"BAD_REQUEST","text":"Plantilla no valida"}}}""",
                        Encoding.UTF8,
                        "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$$"""
                    {
                      "to": "573001112233",
                      "messageCount": 1,
                      "messageId": "infobip-ventana-{{{Guid.NewGuid():N}}}",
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
}
