using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using BuilderTest.Infraestructura;
using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.Infobip.DAO;
using PER.Mensajeria.Entidad.Infobip.DTO;
using PER.Mensajeria.Servicio.Orquestador;

namespace BuilderTest;

/// <summary>
/// Pruebas E2E del camino de un mensaje que PER no puede procesar: no debe llegar a
/// la IA ni generar respuesta, pero si una notificacion al administrador.
/// </summary>
public class IntegracionNoSoportadoInfobipTest
{
    private const string Remitente = "573163432479";

    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromSeconds(40);
    private static readonly TimeSpan IntervaloSondeo = TimeSpan.FromMilliseconds(100);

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
    public async Task WebhookNoSoportado_NoDebeResponderYDebeNotificarAdministrador(
        MotorBaseDatosMigracion motor)
    {
        string messageId = $"infobip-no-soportado-{Guid.NewGuid():N}";
        await using EscenarioNoSoportadoPrueba escenario =
            await EscenarioNoSoportadoPrueba.CrearAsync(motor);
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            DTOResultadoRecepcionWebhookInfobip resultadoRecepcion =
                await escenario.Receptor.RecibirAsync(
                    CrearWebhookNoSoportado(escenario.Cuenta, messageId),
                    timeout.Token);

            EstadoNoSoportadoPrueba estado = await escenario.EsperarEstadoAsync(
                cantidadMensajes: 1,
                cantidadProcesamientosInternos: 0,
                cantidadEnvios: 0,
                timeout.Token);
            NotificacionAdministrador notificacion = await escenario.Pasarela
                .PrimeraNotificacion
                .WaitAsync(timeout.Token);

            DTOResultadoRecepcionMensajeInfobip recepcion = Assert.Single(
                resultadoRecepcion.Resultados);
            Assert.True(recepcion.Registrado);
            Assert.NotEqual("error", recepcion.Estado);
            Assert.Equal(messageId, recepcion.MessageId);

            DAOMensaje mensaje = Assert.Single(estado.Mensajes);
            Assert.Equal("no_soportado", mensaje.IDTipoMensaje);
            Assert.Equal(
                ConversionNoSoportadoInfobip.AvisoNoSoportado,
                mensaje.Contenido);
            Assert.Equal(messageId, mensaje.IdentificadorExternoMensaje);
            Assert.Equal(Remitente, mensaje.TelefonoOrigen);
            Assert.Equal(
                "procesado",
                Assert.Single(estado.ProcesamientosInfobip).IDEstado);

            Assert.Empty(escenario.Ia.Solicitudes);
            Assert.Empty(estado.ProcesamientosInternos);
            Assert.Empty(estado.Envios);
            Assert.Empty(escenario.Http.Peticiones);

            Assert.Equal(
                TipoNotificacionAdministradorConstante.MensajeNoSoportado,
                notificacion.Tipo);
            Assert.Contains(
                "UNSUPPORTED",
                notificacion.Resumen,
                StringComparison.Ordinal);
            Dictionary<string, string> datos = notificacion.Datos.ToDictionary(
                dato => dato.Clave,
                dato => dato.Valor,
                StringComparer.OrdinalIgnoreCase);
            Assert.Equal("UNSUPPORTED", datos["tipo_proveedor"]);
            Assert.Equal(Remitente, datos["remitente"]);
            Assert.Equal(messageId, datos["identificador_externo_mensaje"]);
            Assert.Equal(
                recepcion.IDWebhookReceiptInfobip.ToString(CultureInfo.InvariantCulture),
                datos["id_recepcion_infobip"]);

            DAONotificacionAdministrador guardada = Assert.Single(
                estado.Notificaciones);
            Assert.Equal(
                EstadoNotificacionAdministradorConstante.Enviada,
                guardada.IDEstadoNotificacionAdministrador);
            Assert.NotNull(guardada.FechaEnvio);
            Assert.Equal(mensaje.ID, guardada.IDMensaje);
            Assert.Single(escenario.Pasarela.Recibidas);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task TextoYNoSoportado_DebeResponderSoloAlTexto(
        MotorBaseDatosMigracion motor)
    {
        string messageIdTexto = $"infobip-texto-{Guid.NewGuid():N}";
        string messageIdNoSoportado = $"infobip-no-soportado-{Guid.NewGuid():N}";
        await using EscenarioNoSoportadoPrueba escenario =
            await EscenarioNoSoportadoPrueba.CrearAsync(motor);
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            DTOResultadoRecepcionWebhookInfobip resultadoRecepcion =
                await escenario.Receptor.RecibirAsync(
                    CrearWebhookTextoYNoSoportado(
                        escenario.Cuenta,
                        messageIdTexto,
                        messageIdNoSoportado),
                    timeout.Token);

            EstadoNoSoportadoPrueba estado = await escenario.EsperarEstadoAsync(
                cantidadMensajes: 2,
                cantidadProcesamientosInternos: 1,
                cantidadEnvios: 1,
                timeout.Token);
            PeticionHttpInfobipPrueba peticion = await escenario.Http
                .PrimeraPeticion
                .WaitAsync(timeout.Token);
            NotificacionAdministrador notificacion = await escenario.Pasarela
                .PrimeraNotificacion
                .WaitAsync(timeout.Token);

            Assert.Equal(2, resultadoRecepcion.Resultados.Count);
            Assert.All(
                resultadoRecepcion.Resultados,
                recepcion =>
                {
                    Assert.True(recepcion.Registrado);
                    Assert.NotEqual("error", recepcion.Estado);
                });

            DAOMensaje mensajeTexto = Assert.Single(
                estado.Mensajes,
                mensaje => mensaje.IDTipoMensaje == "texto");
            Assert.Equal("hola", mensajeTexto.Contenido);
            Assert.Equal(messageIdTexto, mensajeTexto.IdentificadorExternoMensaje);
            DAOMensaje mensajeNoSoportado = Assert.Single(
                estado.Mensajes,
                mensaje => mensaje.IDTipoMensaje == "no_soportado");
            Assert.Equal(
                ConversionNoSoportadoInfobip.AvisoNoSoportado,
                mensajeNoSoportado.Contenido);
            Assert.Equal(
                messageIdNoSoportado,
                mensajeNoSoportado.IdentificadorExternoMensaje);
            Assert.All(
                estado.ProcesamientosInfobip,
                procesamiento => Assert.Equal("procesado", procesamiento.IDEstado));

            SolicitudContextoConversacion solicitudIa = Assert.Single(
                escenario.Ia.Solicitudes);
            Assert.Contains(
                solicitudIa.MensajesEntrantes,
                mensaje => mensaje.Contenido == "hola");
            Assert.DoesNotContain(
                solicitudIa.MensajesEntrantes,
                mensaje => mensaje.TipoMensaje == "no_soportado");
            Assert.DoesNotContain(
                solicitudIa.MensajesEntrantes,
                mensaje => mensaje.Contenido == ConversionNoSoportadoInfobip.AvisoNoSoportado);
            Assert.DoesNotContain(
                solicitudIa.MensajesEntrantes,
                mensaje => mensaje.Contenido?.Contains(
                    "UNSUPPORTED",
                    StringComparison.Ordinal) == true);

            DAOProcesamientoInternoMensaje procesamientoInterno = Assert.Single(
                estado.ProcesamientosInternos);
            Assert.Equal(mensajeTexto.ID, procesamientoInterno.IDMensaje);
            Assert.Equal(
                "procesado",
                procesamientoInterno.IDEstadoProcesamientoInternoMensaje);

            DAOEnvioMensaje envio = Assert.Single(estado.Envios);
            Assert.Equal("enviado", envio.IDEstadoEnvioMensaje);
            Assert.Single(escenario.Http.Peticiones);
            Assert.Equal("/whatsapp/1/message/text", peticion.Ruta);

            Assert.Equal(
                TipoNotificacionAdministradorConstante.MensajeNoSoportado,
                notificacion.Tipo);
            Dictionary<string, string> datos = notificacion.Datos.ToDictionary(
                dato => dato.Clave,
                dato => dato.Valor,
                StringComparer.OrdinalIgnoreCase);
            Assert.Equal("UNSUPPORTED", datos["tipo_proveedor"]);
            Assert.Equal(Remitente, datos["remitente"]);
            Assert.Equal(
                messageIdNoSoportado,
                datos["identificador_externo_mensaje"]);

            DAONotificacionAdministrador guardada = Assert.Single(
                estado.Notificaciones);
            Assert.Equal(
                EstadoNotificacionAdministradorConstante.Enviada,
                guardada.IDEstadoNotificacionAdministrador);
            Assert.Equal(mensajeNoSoportado.ID, guardada.IDMensaje);
            Assert.Single(escenario.Pasarela.Recibidas);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task PedidoDesactivado_NoDebeResponderYDebeNotificar(
        MotorBaseDatosMigracion motor)
    {
        string messageId = $"infobip-pedido-desactivado-{Guid.NewGuid():N}";
        await using EscenarioNoSoportadoPrueba escenario =
            await EscenarioNoSoportadoPrueba.CrearAsync(
                motor,
                builder => builder.ConfigurarTiposMensajeEntrada(
                    new ConfiguracionTiposMensajeEntrada
                    {
                        Desactivados = new HashSet<string>(StringComparer.Ordinal)
                        {
                            "pedido"
                        }
                    }));
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            DTOResultadoRecepcionWebhookInfobip resultadoRecepcion =
                await escenario.Receptor.RecibirAsync(
                    CrearWebhookPedido(escenario.Cuenta, messageId),
                    timeout.Token);

            EstadoNoSoportadoPrueba estado = await escenario.EsperarEstadoAsync(
                cantidadMensajes: 1,
                cantidadProcesamientosInternos: 0,
                cantidadEnvios: 0,
                timeout.Token);
            NotificacionAdministrador notificacion = await escenario.Pasarela
                .PrimeraNotificacion
                .WaitAsync(timeout.Token);

            DTOResultadoRecepcionMensajeInfobip recepcion = Assert.Single(
                resultadoRecepcion.Resultados);
            Assert.True(recepcion.Registrado);
            Assert.NotEqual("error", recepcion.Estado);

            DAOMensaje mensaje = Assert.Single(estado.Mensajes);
            Assert.Equal("no_soportado", mensaje.IDTipoMensaje);
            Assert.Equal(
                "[El usuario envi\u00f3 un mensaje de tipo ORDER (pedido), "
                + "que est\u00e1 desactivado]",
                mensaje.Contenido);

            Assert.Empty(estado.Pedidos);
            Assert.Empty(estado.ProcesamientosInternos);
            Assert.Empty(estado.Envios);
            Assert.Empty(escenario.Ia.Solicitudes);
            Assert.Empty(escenario.Http.Peticiones);

            Assert.Equal(
                TipoNotificacionAdministradorConstante.MensajeNoSoportado,
                notificacion.Tipo);
            Dictionary<string, string> datos = notificacion.Datos.ToDictionary(
                dato => dato.Clave,
                dato => dato.Valor,
                StringComparer.OrdinalIgnoreCase);
            Assert.Equal("ORDER", datos["tipo_proveedor"]);
            Assert.Equal("pedido", datos["tipo_generico"]);
            Assert.Equal("tipo_desactivado", datos["motivo"]);
            Assert.Equal(Remitente, datos["remitente"]);
            Assert.Equal(
                recepcion.IDWebhookReceiptInfobip.ToString(CultureInfo.InvariantCulture),
                datos["id_recepcion_infobip"]);

            DAONotificacionAdministrador guardada = Assert.Single(
                estado.Notificaciones);
            Assert.Equal(
                EstadoNotificacionAdministradorConstante.Enviada,
                guardada.IDEstadoNotificacionAdministrador);
            Assert.Equal(mensaje.ID, guardada.IDMensaje);
            Assert.Single(escenario.Pasarela.Recibidas);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    private static DTOInfobipWebhook CrearWebhookNoSoportado(
        string cuenta,
        string messageId)
    {
        return new DTOInfobipWebhook
        {
            MessageCount = 1,
            PendingMessageCount = 0,
            Results =
            [
                CrearResultadoInfobip(
                    cuenta,
                    messageId,
                    new DTOInfobipMessage { Type = "UNSUPPORTED" })
            ]
        };
    }

    private static DTOInfobipWebhook CrearWebhookPedido(
        string cuenta,
        string messageId)
    {
        return new DTOInfobipWebhook
        {
            MessageCount = 1,
            PendingMessageCount = 0,
            Results =
            [
                CrearResultadoInfobip(
                    cuenta,
                    messageId,
                    new DTOInfobipMessage
                    {
                        Type = "ORDER",
                        CatalogId = "catalogo-1",
                        Text = "Nota del pedido",
                        ProductItems =
                        [
                            new DTOInfobipOrderProductItem
                            {
                                Currency = "COP",
                                ItemPrice = 10000m,
                                ProductRetailerId = "prod-1",
                                Quantity = 1
                            }
                        ]
                    })
            ]
        };
    }

    private static DTOInfobipWebhook CrearWebhookTextoYNoSoportado(
        string cuenta,
        string messageIdTexto,
        string messageIdNoSoportado)
    {
        return new DTOInfobipWebhook
        {
            MessageCount = 2,
            PendingMessageCount = 0,
            Results =
            [
                CrearResultadoInfobip(
                    cuenta,
                    messageIdTexto,
                    new DTOInfobipMessage
                    {
                        Type = "TEXT",
                        Text = "hola"
                    }),
                CrearResultadoInfobip(
                    cuenta,
                    messageIdNoSoportado,
                    new DTOInfobipMessage { Type = "UNSUPPORTED" })
            ]
        };
    }

    private static DTOInfobipResult CrearResultadoInfobip(
        string cuenta,
        string messageId,
        DTOInfobipMessage mensaje)
    {
        return new DTOInfobipResult
        {
            From = Remitente,
            To = cuenta,
            IntegrationType = "WHATSAPP",
            ReceivedAt = "2026-08-07T12:00:00.000+0000",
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

    private sealed record EstadoNoSoportadoPrueba(
        IReadOnlyList<DAOMensaje> Mensajes,
        IReadOnlyList<DAOProcesamientoMensajeEntranteInfobip> ProcesamientosInfobip,
        IReadOnlyList<DAOProcesamientoInternoMensaje> ProcesamientosInternos,
        IReadOnlyList<DAOEnvioMensaje> Envios,
        IReadOnlyList<DAONotificacionAdministrador> Notificaciones,
        IReadOnlyList<DAOPedidoMensaje> Pedidos);

    private sealed class EscenarioNoSoportadoPrueba : IAsyncDisposable
    {
        private readonly EsquemaPruebaMensajeria esquema;
        private readonly ServiceProvider proveedor;

        private EscenarioNoSoportadoPrueba(
            EsquemaPruebaMensajeria esquema,
            string cuenta,
            ServiceProvider proveedor,
            HttpInfobipPrueba http,
            RegistroLoggerPrueba registroLogger,
            ContextoConversacionInfobipPrueba ia,
            EstadoPasarelaNotificacionAdministradorPrueba pasarela,
            IReadOnlyList<IHostedService> hostedServices)
        {
            this.esquema = esquema;
            this.proveedor = proveedor;
            Cuenta = cuenta;
            Http = http;
            RegistroLogger = registroLogger;
            Ia = ia;
            Pasarela = pasarela;
            HostedServices = hostedServices;
        }

        public string Cuenta { get; }

        public HttpInfobipPrueba Http { get; }

        public RegistroLoggerPrueba RegistroLogger { get; }

        public ContextoConversacionInfobipPrueba Ia { get; }

        public EstadoPasarelaNotificacionAdministradorPrueba Pasarela { get; }

        private IReadOnlyList<IHostedService> HostedServices { get; }

        public IRecepcionWebhookInfobipAPI Receptor => proveedor
            .GetRequiredService<IRecepcionWebhookInfobipAPI>();

        public static async Task<EscenarioNoSoportadoPrueba> CrearAsync(
            MotorBaseDatosMigracion motor,
            Action<IMensajeriaBuilder>? configurar = null)
        {
            string cuenta = $"cuenta_nosoportado_{Guid.NewGuid():N}";
            EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
                motor,
                "nosoportado",
                incluirInfobip: true);
            HttpInfobipPrueba http = new();
            RegistroLoggerPrueba registroLogger = new();
            ContextoConversacionInfobipPrueba ia = new();
            EstadoPasarelaNotificacionAdministradorPrueba pasarela = new();
            ServiceCollection servicios = new();
            servicios.AddLogging(builder =>
            {
                builder.SetMinimumLevel(LogLevel.Information);
                builder.AddProvider(new LoggerProviderPrueba(registroLogger));
            });
            servicios.AddSingleton<IContextoConversacionServicio>(ia);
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
                    .AgregarWorkerOrquestador()
                    .AgregarPasarelaNotificacionAdministrador<
                        PasarelaNotificacionAdministradorPrueba>()
                    .AgregarWorkerMensajeriaInfobip(
                        new Uri("https://api.infobip.test"),
                        "api-key-prueba");

                configurar?.Invoke(builder);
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
                await CrearCuentaCanalAsync(proveedor, cuenta);
                List<IHostedService> hostedServices = proveedor
                    .GetServices<IHostedService>()
                    .ToList();

                return new EscenarioNoSoportadoPrueba(
                    esquema,
                    cuenta,
                    proveedor,
                    http,
                    registroLogger,
                    ia,
                    pasarela,
                    hostedServices);
            }
            catch
            {
                await proveedor.DisposeAsync();
                await esquema.DisposeAsync();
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

        public async Task<EstadoNoSoportadoPrueba> EsperarEstadoAsync(
            int cantidadMensajes,
            int cantidadProcesamientosInternos,
            int cantidadEnvios,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                using IServiceScope alcance = proveedor.CreateScope();
                MensajeriaContextoDB contexto = alcance.ServiceProvider
                    .GetRequiredService<MensajeriaContextoDB>();

                List<DAOMensaje> mensajes = await contexto.Mensajes
                    .AsNoTracking()
                    .Where(mensaje => mensaje.IDDireccionMensaje == "entrada")
                    .ToListAsync(cancellationToken);
                List<DAOProcesamientoMensajeEntranteInfobip> procesamientosInfobip =
                    await contexto.ProcesamientosMensajeEntranteInfobip
                        .AsNoTracking()
                        .ToListAsync(cancellationToken);
                List<DAOProcesamientoInternoMensaje> procesamientosInternos =
                    await contexto.ProcesamientosInternosMensaje
                        .AsNoTracking()
                        .ToListAsync(cancellationToken);
                List<DAOEnvioMensaje> envios = await contexto.EnviosMensaje
                    .AsNoTracking()
                    .ToListAsync(cancellationToken);
                List<DAONotificacionAdministrador> notificaciones = await contexto
                    .NotificacionesAdministrador
                    .AsNoTracking()
                    .Include(notificacion => notificacion.Datos)
                    .ToListAsync(cancellationToken);
                List<DAOPedidoMensaje> pedidos = await contexto.PedidosMensaje
                    .AsNoTracking()
                    .ToListAsync(cancellationToken);

                LanzarSiHayError(procesamientosInfobip, "Infobip");
                LanzarSiHayError(procesamientosInternos, "interno");
                LanzarSiHayError(envios, "envio");

                bool listo = mensajes.Count == cantidadMensajes
                    && procesamientosInfobip.Count == cantidadMensajes
                    && procesamientosInfobip.All(
                        procesamiento => procesamiento.IDEstado == "procesado")
                    && procesamientosInternos.Count == cantidadProcesamientosInternos
                    && procesamientosInternos.All(
                        procesamiento => procesamiento
                            .IDEstadoProcesamientoInternoMensaje == "procesado")
                    && envios.Count == cantidadEnvios
                    && envios.All(envio => envio.IDEstadoEnvioMensaje == "enviado")
                    && notificaciones.Count == 1
                    && notificaciones[0].IDEstadoNotificacionAdministrador
                        == EstadoNotificacionAdministradorConstante.Enviada;

                if (listo)
                {
                    return new EstadoNoSoportadoPrueba(
                        mensajes,
                        procesamientosInfobip,
                        procesamientosInternos,
                        envios,
                        notificaciones,
                        pedidos);
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await proveedor.DisposeAsync();
            await esquema.DisposeAsync();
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

        private static void LanzarSiHayError(
            IEnumerable<DAOProcesamientoMensajeEntranteInfobip> procesamientos,
            string ambito)
        {
            DAOProcesamientoMensajeEntranteInfobip? conError = procesamientos
                .FirstOrDefault(procesamiento => procesamiento.IDEstado == "error");
            if (conError is not null)
            {
                throw new InvalidOperationException(
                    $"El procesamiento {ambito} termino en error: {conError.Error}");
            }
        }

        private static void LanzarSiHayError(
            IEnumerable<DAOProcesamientoInternoMensaje> procesamientos,
            string ambito)
        {
            DAOProcesamientoInternoMensaje? conError = procesamientos
                .FirstOrDefault(procesamiento => procesamiento
                    .IDEstadoProcesamientoInternoMensaje == "error");
            if (conError is not null)
            {
                throw new InvalidOperationException(
                    $"El procesamiento {ambito} termino en error: {conError.Error}");
            }
        }

        private static void LanzarSiHayError(
            IEnumerable<DAOEnvioMensaje> envios,
            string ambito)
        {
            DAOEnvioMensaje? conError = envios
                .FirstOrDefault(envio => envio.IDEstadoEnvioMensaje == "fallido");
            if (conError is not null)
            {
                throw new InvalidOperationException(
                    $"El procesamiento {ambito} termino en fallido: {conError.Error}");
            }
        }
    }

    private sealed class ContextoConversacionInfobipPrueba :
        IContextoConversacionServicio
    {
        private readonly ConcurrentQueue<SolicitudContextoConversacion> solicitudes =
            new();

        public IReadOnlyList<SolicitudContextoConversacion> Solicitudes =>
            solicitudes.ToList();

        public Task<ResultadoContextoConversacion> ResolverAsync(
            SolicitudContextoConversacion solicitud,
            CancellationToken cancellationToken)
        {
            solicitudes.Enqueue(solicitud);
            return Task.FromResult(new ResultadoContextoConversacion
            {
                TipoResultado = ResultadoContextoConversacionTipo.ConSalidas,
                MensajesSalientes =
                [
                    new MensajeSalienteContexto
                    {
                        TipoMensaje = "texto",
                        TelefonoOrigen = solicitud.TelefonoDestino,
                        TelefonoDestino = solicitud.TelefonoOrigen,
                        Contenido = "respuesta a hola",
                        FechaMensaje = DateTime.Now
                    }
                ]
            });
        }
    }

    private sealed class HttpInfobipPrueba : HttpMessageHandler
    {
        private readonly ConcurrentQueue<PeticionHttpInfobipPrueba> peticiones = new();
        private readonly TaskCompletionSource<PeticionHttpInfobipPrueba> primera = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyList<PeticionHttpInfobipPrueba> Peticiones =>
            peticiones.ToList();

        public Task<PeticionHttpInfobipPrueba> PrimeraPeticion => primera.Task;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string cuerpo = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            PeticionHttpInfobipPrueba peticion = new(
                request.RequestUri?.AbsolutePath ?? string.Empty,
                cuerpo);
            peticiones.Enqueue(peticion);
            primera.TrySetResult(peticion);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                      "to": "573163432479",
                      "messageCount": 1,
                      "messageId": "infobip-respuesta-1",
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
