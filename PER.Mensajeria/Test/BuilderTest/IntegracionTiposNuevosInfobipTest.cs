using System.Collections.Concurrent;
using System.Net;
using System.Text;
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
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Core.Comandos;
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
/// Pruebas E2E de los tipos de mensaje nuevos y de la cita del mensaje respondido:
/// Infobip simulado -> persistencia -> contexto de la IA simulada -> respuesta.
/// </summary>
public class IntegracionTiposNuevosInfobipTest
{
    private const string Remitente = "573163432479";
    private const string MessageIdPrimeraSalida = "wamid-prueba-A";
    private const string RespuestaPrimeraSalida = "Sí, a todo el país";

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
    public async Task RespuestaCitandoMensajeEnviado_IADebeVerEnRespuestaA(
        MotorBaseDatosMigracion motor)
    {
        string messageIdPregunta = $"infobip-pregunta-{Guid.NewGuid():N}";
        string messageIdRespuesta = $"infobip-respuesta-cita-{Guid.NewGuid():N}";
        await using EscenarioTiposNuevosPrueba escenario =
            await EscenarioTiposNuevosPrueba.CrearAsync(
                motor,
                RespuestaPrimeraSalida);
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    messageIdPregunta,
                    "¿tienen envío?"),
                timeout.Token);
            DAOMensaje mensajeEnviado = await escenario.EsperarMensajeSalidaAsync(
                RespuestaPrimeraSalida,
                timeout.Token);

            Assert.Equal(
                MessageIdPrimeraSalida,
                mensajeEnviado.IdentificadorExternoMensaje);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    messageIdRespuesta,
                    "¿y cuánto cuesta?",
                    mensajeEnviado.IdentificadorExternoMensaje),
                timeout.Token);
            SolicitudIaPrueba segundaSolicitud = await escenario
                .EsperarSolicitudIaAsync(2, timeout.Token);
            DAOMensaje mensajeEntrante = await escenario.EsperarMensajeEntradaAsync(
                messageIdRespuesta,
                timeout.Token);

            Assert.Equal(
                "En respuesta a: «Sí, a todo el país» — ¿y cuánto cuesta?",
                ObtenerTextoEntrada(segundaSolicitud, mensajeEntrante.ID));
            Assert.Equal(
                mensajeEnviado.ID,
                mensajeEntrante.IDMensajeReferido);
            Assert.NotNull(mensajeEntrante.IdentificadorExternoMensajeReferido);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task RespuestaABoton_IADebeVerLaOpcionElegida(
        MotorBaseDatosMigracion motor)
    {
        string messageIdPregunta = $"infobip-pregunta-{Guid.NewGuid():N}";
        string messageIdBoton = $"infobip-boton-{Guid.NewGuid():N}";
        await using EscenarioTiposNuevosPrueba escenario =
            await EscenarioTiposNuevosPrueba.CrearAsync(
                motor,
                RespuestaPrimeraSalida);
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    messageIdPregunta,
                    "¿tienen envío?"),
                timeout.Token);
            DAOMensaje mensajeEnviado = await escenario.EsperarMensajeSalidaAsync(
                RespuestaPrimeraSalida,
                timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookBoton(
                    escenario.Cuenta,
                    messageIdBoton,
                    "si",
                    "Sí",
                    mensajeEnviado.IdentificadorExternoMensaje),
                timeout.Token);
            SolicitudIaPrueba segundaSolicitud = await escenario
                .EsperarSolicitudIaAsync(2, timeout.Token);
            DAOMensaje mensajeEntrante = await escenario.EsperarMensajeEntradaAsync(
                messageIdBoton,
                timeout.Token);

            Assert.Equal(
                "Eligió «Sí» (id: si) a la pregunta: «Sí, a todo el país»",
                ObtenerTextoEntrada(segundaSolicitud, mensajeEntrante.ID));
            Assert.Equal(
                mensajeEnviado.ID,
                mensajeEntrante.IDMensajeReferido);

            using IServiceScope alcance = escenario.CrearAlcance();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DAORespuestaInteractivaMensaje respuesta = await contexto
                .RespuestasInteractivasMensaje
                .AsNoTracking()
                .SingleAsync(
                    respuestaActual => respuestaActual.IDMensaje == mensajeEntrante.ID,
                    timeout.Token);

            Assert.Equal("si", respuesta.IdentificadorOpcion);
            Assert.Equal("Sí", respuesta.TituloOpcion);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Reaccion_DebeRegistrarseSinOrquestar(
        MotorBaseDatosMigracion motor)
    {
        string messageIdPregunta = $"infobip-pregunta-{Guid.NewGuid():N}";
        string messageIdReaccion = $"infobip-reaccion-{Guid.NewGuid():N}";
        await using EscenarioTiposNuevosPrueba escenario =
            await EscenarioTiposNuevosPrueba.CrearAsync(
                motor,
                RespuestaPrimeraSalida);
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    messageIdPregunta,
                    "¿tienen envío?"),
                timeout.Token);
            DAOMensaje mensajeEnviado = await escenario.EsperarMensajeSalidaAsync(
                RespuestaPrimeraSalida,
                timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookReaccion(
                    escenario.Cuenta,
                    messageIdReaccion,
                    "👍",
                    mensajeEnviado.IdentificadorExternoMensaje),
                timeout.Token);
            DAOMensaje mensajeReaccion = await escenario.EsperarMensajeEntradaAsync(
                messageIdReaccion,
                timeout.Token);

            using IServiceScope alcance = escenario.CrearAlcance();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            List<DAOProcesamientoInternoMensaje> procesamientos = await contexto
                .ProcesamientosInternosMensaje
                .AsNoTracking()
                .ToListAsync(timeout.Token);
            List<DAONotificacionAdministrador> notificaciones = await contexto
                .NotificacionesAdministrador
                .AsNoTracking()
                .ToListAsync(timeout.Token);

            Assert.Equal("reaccion", mensajeReaccion.IDTipoMensaje);
            Assert.Equal("👍", mensajeReaccion.Contenido);
            Assert.Equal(mensajeEnviado.ID, mensajeReaccion.IDMensajeReferido);
            Assert.DoesNotContain(
                procesamientos,
                procesamiento => procesamiento.IDMensaje == mensajeReaccion.ID);
            Assert.Equal(
                1,
                procesamientos.Count(procesamiento =>
                    procesamiento.IDTipoProcesamientoInternoMensaje == "orquestar_entrada"));
            Assert.Empty(notificaciones);
            Assert.Empty(escenario.Pasarela.Recibidas);
            Assert.Single(escenario.Ia.Solicitudes);
            Assert.Single(escenario.Http.Peticiones);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Contacto_IADebeVerElContacto(
        MotorBaseDatosMigracion motor)
    {
        string messageId = $"infobip-contacto-{Guid.NewGuid():N}";
        await using EscenarioTiposNuevosPrueba escenario =
            await EscenarioTiposNuevosPrueba.CrearAsync(motor);
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookContacto(escenario.Cuenta, messageId),
                timeout.Token);
            SolicitudIaPrueba solicitud = await escenario.EsperarSolicitudIaAsync(
                1,
                timeout.Token);
            DAOMensaje mensaje = await escenario.EsperarMensajeEntradaAsync(
                messageId,
                timeout.Token);

            Assert.Equal("contacto", mensaje.IDTipoMensaje);
            Assert.Equal(
                "Compartió el contacto: Juan Pérez · tel +57 300 123 4567 (WORK) "
                    + "· Cl 10 # 20-30, Bogotá",
                ObtenerTextoEntrada(solicitud, mensaje.ID));

            using IServiceScope alcance = escenario.CrearAlcance();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DAOContacto contacto = await contexto.Contactos
                .AsNoTracking()
                .SingleAsync(
                    contactoActual => contactoActual.IDMensaje == mensaje.ID,
                    timeout.Token);
            DAODatoContacto dato = await contexto.DatosContacto
                .AsNoTracking()
                .SingleAsync(
                    datoActual => datoActual.IDContacto == contacto.ID,
                    timeout.Token);
            DAODireccionContacto direccion = await contexto.DireccionesContacto
                .AsNoTracking()
                .SingleAsync(
                    direccionActual => direccionActual.IDContacto == contacto.ID,
                    timeout.Token);

            Assert.Equal("Juan Pérez", contacto.NombreFormateado);
            Assert.Equal(TipoDatoContactoConstante.Telefono, dato.IDTipoDatoContacto);
            Assert.Equal("+57 300 123 4567", dato.Valor);
            Assert.Equal("WORK", dato.Etiqueta);
            Assert.Equal("573001234567", dato.IdentificadorWhatsapp);
            Assert.Equal("Cl 10 # 20-30", direccion.Calle);
            Assert.Equal("Bogotá", direccion.Ciudad);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Pedido_IADebeVerElPedido(
        MotorBaseDatosMigracion motor)
    {
        string messageId = $"infobip-pedido-{Guid.NewGuid():N}";
        await using EscenarioTiposNuevosPrueba escenario =
            await EscenarioTiposNuevosPrueba.CrearAsync(motor);
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookPedido(escenario.Cuenta, messageId),
                timeout.Token);
            SolicitudIaPrueba solicitud = await escenario.EsperarSolicitudIaAsync(
                1,
                timeout.Token);
            DAOMensaje mensaje = await escenario.EsperarMensajeEntradaAsync(
                messageId,
                timeout.Token);

            Assert.Equal("pedido", mensaje.IDTipoMensaje);
            Assert.Equal(
                "Envió un pedido del catálogo catalogo-1: 2 × prod-1 (10.000 COP c/u); "
                    + "1 × prod-2 (5.500 COP c/u). Nota: «Nota del pedido»",
                ObtenerTextoEntrada(solicitud, mensaje.ID));

            using IServiceScope alcance = escenario.CrearAlcance();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DAOPedidoMensaje pedido = await contexto.PedidosMensaje
                .AsNoTracking()
                .SingleAsync(
                    pedidoActual => pedidoActual.IDMensaje == mensaje.ID,
                    timeout.Token);
            List<DAOProductoPedidoMensaje> productos = await contexto
                .ProductosPedidoMensaje
                .AsNoTracking()
                .Where(producto => producto.IDPedidoMensaje == pedido.ID)
                .OrderBy(producto => producto.Orden)
                .ToListAsync(timeout.Token);

            Assert.Equal("catalogo-1", pedido.IdentificadorCatalogo);
            Assert.Equal(2, productos.Count);
            Assert.Equal("prod-1", productos[0].IdentificadorProducto);
            Assert.Equal(2, productos[0].Cantidad);
            Assert.Equal(10000m, productos[0].PrecioUnitario);
            Assert.Equal("COP", productos[0].Moneda);
            Assert.Equal("prod-2", productos[1].IdentificadorProducto);
            Assert.Equal(1, productos[1].Cantidad);
            Assert.Equal(5500m, productos[1].PrecioUnitario);
            Assert.Equal("COP", productos[1].Moneda);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    private static string ObtenerTextoEntrada(
        SolicitudIaPrueba solicitud,
        long idMensaje)
    {
        EntradaIaPrueba entrada = Assert.Single(
            solicitud.Entradas,
            entradaActual => entradaActual.TipoEntrada == "mensaje_entrada"
                && entradaActual.IDMensaje == idMensaje);
        return entrada.Contenido ?? string.Empty;
    }

    private static DTOInfobipWebhook CrearWebhookTexto(
        string cuenta,
        string messageId,
        string texto,
        string? identificadorReferido = null)
    {
        return CrearWebhook(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = "TEXT",
                Text = texto
            },
            identificadorReferido);
    }

    private static DTOInfobipWebhook CrearWebhookBoton(
        string cuenta,
        string messageId,
        string idOpcion,
        string titulo,
        string identificadorReferido)
    {
        return CrearWebhook(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = "INTERACTIVE_BUTTON_REPLY",
                Id = idOpcion,
                Title = titulo
            },
            identificadorReferido);
    }

    private static DTOInfobipWebhook CrearWebhookReaccion(
        string cuenta,
        string messageId,
        string emoji,
        string identificadorReferido)
    {
        return CrearWebhook(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = "REACTION",
                Emoji = emoji,
                Action = "ADDED"
            },
            identificadorReferido);
    }

    private static DTOInfobipWebhook CrearWebhookContacto(
        string cuenta,
        string messageId)
    {
        return CrearWebhook(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = "CONTACT",
                Contacts =
                [
                    new DTOInfobipSharedContact
                    {
                        Name = new DTOInfobipContactName
                        {
                            FormattedName = "Juan Pérez"
                        },
                        Phones =
                        [
                            new DTOInfobipContactPhone
                            {
                                Phone = "+57 300 123 4567",
                                Type = "WORK",
                                WaId = "573001234567"
                            }
                        ],
                        Addresses =
                        [
                            new DTOInfobipContactAddress
                            {
                                Street = "Cl 10 # 20-30",
                                City = "Bogotá"
                            }
                        ]
                    }
                ]
            });
    }

    private static DTOInfobipWebhook CrearWebhookPedido(
        string cuenta,
        string messageId)
    {
        return CrearWebhook(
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
                        Quantity = 2
                    },
                    new DTOInfobipOrderProductItem
                    {
                        Currency = "COP",
                        ItemPrice = 5500m,
                        ProductRetailerId = "prod-2",
                        Quantity = 1
                    }
                ]
            });
    }

    private static DTOInfobipWebhook CrearWebhook(
        string cuenta,
        string messageId,
        DTOInfobipMessage mensaje,
        string? identificadorReferido = null)
    {
        if (identificadorReferido is not null)
        {
            mensaje.Context = new DTOInfobipContext
            {
                Id = identificadorReferido
            };
        }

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
                }
            ]
        };
    }

    private sealed record EntradaIaPrueba(
        long? IDMensaje,
        string TipoEntrada,
        string? Contenido);

    private sealed record SolicitudIaPrueba(
        long IDMensaje,
        IReadOnlyList<EntradaIaPrueba> Entradas);

    private sealed class EstadoIntencionPrueba
    {
        private readonly object candado = new();
        private readonly List<SolicitudIaPrueba> solicitudes = [];
        private readonly Queue<string> respuestas = new();

        public IReadOnlyList<SolicitudIaPrueba> Solicitudes
        {
            get
            {
                lock (candado)
                {
                    return solicitudes.ToList();
                }
            }
        }

        public void AgregarRespuesta(string contenido)
        {
            lock (candado)
            {
                respuestas.Enqueue(contenido);
            }
        }

        public void Registrar(SolicitudIntencionContexto solicitud)
        {
            SolicitudIaPrueba instantanea = new(
                solicitud.Solicitud.IDMensaje,
                solicitud.MetadataEntradasContextoIA
                    .Select(entrada => new EntradaIaPrueba(
                        entrada.IDMensaje,
                        entrada.IDTipoEntradaContextoIA,
                        entrada.Contenido))
                    .ToList());

            lock (candado)
            {
                solicitudes.Add(instantanea);
            }
        }

        public string? SiguienteRespuesta()
        {
            lock (candado)
            {
                return respuestas.Count == 0
                    ? null
                    : respuestas.Dequeue();
            }
        }
    }

    private sealed class IntencionTiposNuevosPrueba :
        IIntencionContextoConversacionServicio
    {
        private readonly EstadoIntencionPrueba estado;

        public IntencionTiposNuevosPrueba(EstadoIntencionPrueba estado)
        {
            this.estado = estado;
        }

        public Task<ResultadoIntencionContexto> DecidirAsync(
            SolicitudIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            estado.Registrar(solicitud);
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
                    "no responder"));
            }

            return Task.FromResult(ResultadoIntencionContexto.Responder(
                informacionTecnica,
                "responder",
                new MensajeSalienteContexto
                {
                    TipoMensaje = TipoMensajeConstante.Texto,
                    TelefonoOrigen = solicitud.Solicitud.TelefonoDestino,
                    TelefonoDestino = solicitud.Solicitud.TelefonoOrigen,
                    Contenido = respuesta,
                    FechaMensaje = DateTime.Now
                }));
        }

        public Task<ResultadoCompactacionIntencionContexto> CompactarAsync(
            SolicitudCompactacionIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class CatalogoSinComandosPrueba :
        IProveedorCatalogoComandoContextoServicio
    {
        public Task<IReadOnlyList<ComandoContexto>> ObtenerAsync(
            SolicitudContextoConversacion solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<ComandoContexto>>([]);
        }
    }

    private sealed class EjecutorSinComandosPrueba :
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

    private sealed class EscenarioTiposNuevosPrueba : IAsyncDisposable
    {
        private readonly EsquemaPruebaMensajeria esquema;
        private readonly ServiceProvider proveedor;

        private EscenarioTiposNuevosPrueba(
            EsquemaPruebaMensajeria esquema,
            string cuenta,
            ServiceProvider proveedor,
            HttpInfobipPrueba http,
            RegistroLoggerPrueba registroLogger,
            EstadoIntencionPrueba ia,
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

        public EstadoIntencionPrueba Ia { get; }

        public EstadoPasarelaNotificacionAdministradorPrueba Pasarela { get; }

        private IReadOnlyList<IHostedService> HostedServices { get; }

        public IRecepcionWebhookInfobipAPI Receptor => proveedor
            .GetRequiredService<IRecepcionWebhookInfobipAPI>();

        public static async Task<EscenarioTiposNuevosPrueba> CrearAsync(
            MotorBaseDatosMigracion motor,
            params string[] respuestasIa)
        {
            string cuenta = $"cuenta_tipos_nuevos_{Guid.NewGuid():N}";
            EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
                motor,
                "tipos_nuevos",
                incluirInfobip: true);
            HttpInfobipPrueba http = new([MessageIdPrimeraSalida]);
            RegistroLoggerPrueba registroLogger = new();
            EstadoIntencionPrueba ia = new();
            EstadoPasarelaNotificacionAdministradorPrueba pasarela = new();
            foreach (string respuesta in respuestasIa)
            {
                ia.AgregarRespuesta(respuesta);
            }

            ServiceCollection servicios = new();
            servicios.AddLogging(builder =>
            {
                builder.SetMinimumLevel(LogLevel.Information);
                builder.AddProvider(new LoggerProviderPrueba(registroLogger));
            });
            servicios.AddSingleton(ia);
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
                    .ConfigurarContexto(contexto => contexto
                        .UsarCatalogoComandos<CatalogoSinComandosPrueba>()
                        .UsarEjecutorComandos<EjecutorSinComandosPrueba>()
                        .UsarIntencion<IntencionTiposNuevosPrueba>())
                    .AgregarWorkerOrquestador()
                    .AgregarPasarelaNotificacionAdministrador<
                        PasarelaNotificacionAdministradorPrueba>()
                    .AgregarWorkerMensajeriaInfobip(
                        new Uri("https://api.infobip.test"),
                        "api-key-prueba");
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

                return new EscenarioTiposNuevosPrueba(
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

        public IServiceScope CrearAlcance()
        {
            return proveedor.CreateScope();
        }

        public async Task<SolicitudIaPrueba> EsperarSolicitudIaAsync(
            int cantidad,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                IReadOnlyList<SolicitudIaPrueba> solicitudes = Ia.Solicitudes;
                if (solicitudes.Count >= cantidad)
                {
                    return solicitudes[cantidad - 1];
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<DAOMensaje> EsperarMensajeSalidaAsync(
            string contenido,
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
                        mensajeActual => mensajeActual.IDDireccionMensaje == "salida"
                            && mensajeActual.Contenido == contenido,
                        cancellationToken);

                if (mensaje is not null)
                {
                    DAOEnvioMensaje? envio = await contexto.EnviosMensaje
                        .AsNoTracking()
                        .SingleOrDefaultAsync(
                            envioActual => envioActual.IDMensaje == mensaje.ID,
                            cancellationToken);

                    if (envio?.IDEstadoEnvioMensaje == "fallido")
                    {
                        throw new InvalidOperationException(
                            $"El envio del mensaje {mensaje.ID} termino fallido: {envio.Error}");
                    }

                    if (envio?.IDEstadoEnvioMensaje == "enviado"
                        && !string.IsNullOrWhiteSpace(mensaje.IdentificadorExternoMensaje))
                    {
                        return mensaje;
                    }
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
                        $"El procesamiento Infobip del mensaje {messageId} termino en error: "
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
    }

    private sealed class HttpInfobipPrueba : HttpMessageHandler
    {
        private readonly ConcurrentQueue<PeticionHttpInfobipPrueba> peticiones = new();
        private readonly Queue<string> identificadores;

        public HttpInfobipPrueba(IEnumerable<string> identificadores)
        {
            this.identificadores = new Queue<string>(identificadores);
        }

        public IReadOnlyList<PeticionHttpInfobipPrueba> Peticiones =>
            peticiones.ToList();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string cuerpo = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            string messageId;
            lock (identificadores)
            {
                messageId = identificadores.Count > 0
                    ? identificadores.Dequeue()
                    : $"infobip-{Guid.NewGuid():N}";
                peticiones.Enqueue(new PeticionHttpInfobipPrueba(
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
