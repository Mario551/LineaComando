using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.Infobip.InformeEntrega;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.Infobip.DAO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace AplicacionTest;

public class ProcesarInformeEntregaInfobipTest
{
    private const string MessageId = "2b1ebae5-efe7-4ff0-9947-1b4b90e468ac";
    private const string Destinatario = "573000000001";

    private static readonly string[] ClavesDatos7010 =
    [
        "id_mensaje",
        "id_conversacion",
        "id_envio_mensaje",
        "message_id_infobip",
        "destinatario",
        "estado_infobip",
        "grupo_estado_infobip",
        "id_error_infobip",
        "error_infobip",
        "descripcion_error_infobip",
        "error_permanente",
        "enviado_en",
        "finalizado_en",
        "callback_data"
    ];

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task InformeEntrega_Entregado_DebeMarcarEntregado(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(
            motor,
            incluirInfobip: true);
        EscenarioInforme escenario = await CrearEscenarioAsync(
            baseDatos,
            EstadoEnvioMensajeConstante.Enviado,
            MessageId);

        IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip> resultados =
            await ProcesarAsync(baseDatos, CrearInformeEntregado(MessageId));

        DTOResultadoRecepcionInformeEntregaInfobip resultado = Assert.Single(resultados);
        Assert.True(resultado.Registrado);
        Assert.False(resultado.Ignorado);
        Assert.Equal(EstadoEnvioMensajeConstante.Entregado, resultado.Estado);
        Assert.Equal(escenario.IDEnvioMensaje, resultado.IDEnvioMensaje);

        await using MensajeriaContextoPrueba consulta = new(baseDatos);
        DAOInformeEntregaInfobip informe = await consulta.Contexto
            .Set<DAOInformeEntregaInfobip>()
            .AsNoTracking()
            .SingleAsync();
        Assert.Equal(MessageId, informe.MessageIDInfobip);
        Assert.Equal(escenario.IDIntentoEnvioMensaje, informe.IDIntentoEnvioMensajeInfobip);
        Assert.Equal(5, informe.IDEstadoInfobip);
        Assert.Equal("DELIVERED", informe.GrupoEstadoInfobip);
        Assert.Equal(0, informe.IDErrorInfobip);
        Assert.False(informe.ErrorPermanente);
        Assert.Equal(Destinatario, informe.Destinatario);
        Assert.Equal("WHATSAPP", informe.Canal);

        DAOEnvioMensaje envio = await consulta.Contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == escenario.IDEnvioMensaje);
        Assert.Equal(EstadoEnvioMensajeConstante.Entregado, envio.IDEstadoEnvioMensaje);
        Assert.Empty(await consulta.Contexto.NotificacionesAdministrador
            .AsNoTracking()
            .ToListAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task InformeEntrega_7010_DebeMarcarNoEntregadoYNotificar(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(
            motor,
            incluirInfobip: true);
        EscenarioInforme escenario = await CrearEscenarioAsync(
            baseDatos,
            EstadoEnvioMensajeConstante.Enviado,
            MessageId);

        IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip> resultados =
            await ProcesarAsync(baseDatos, CrearInforme7010(MessageId));

        DTOResultadoRecepcionInformeEntregaInfobip resultado = Assert.Single(resultados);
        Assert.True(resultado.Registrado);
        Assert.Equal(EstadoEnvioMensajeConstante.NoEntregado, resultado.Estado);

        await using MensajeriaContextoPrueba consulta = new(baseDatos);
        DAOInformeEntregaInfobip informe = await consulta.Contexto
            .Set<DAOInformeEntregaInfobip>()
            .AsNoTracking()
            .SingleAsync();
        Assert.Equal(escenario.IDIntentoEnvioMensaje, informe.IDIntentoEnvioMensajeInfobip);
        Assert.Equal(9, informe.IDEstadoInfobip);
        Assert.Equal(7010, informe.IDErrorInfobip);
        Assert.Equal("EC_NO_SESSION", informe.ErrorInfobip);
        Assert.True(informe.ErrorPermanente);

        DAOEnvioMensaje envio = await consulta.Contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == escenario.IDEnvioMensaje);
        Assert.Equal(EstadoEnvioMensajeConstante.NoEntregado, envio.IDEstadoEnvioMensaje);
        Assert.Contains("7010", envio.Error, StringComparison.Ordinal);
        Assert.Contains("EC_NO_SESSION", envio.Error, StringComparison.Ordinal);

        List<DAONotificacionAdministrador> notificaciones = await consulta.Contexto
            .NotificacionesAdministrador
            .AsNoTracking()
            .Include(notificacion => notificacion.Datos)
            .ToListAsync();
        DAONotificacionAdministrador notificacion = Assert.Single(notificaciones);
        Assert.Equal(
            TipoNotificacionAdministradorConstante.MensajeNoEntregado,
            notificacion.IDTipoNotificacionAdministrador);
        Assert.Equal(
            "Mensaje no entregado a 573000000001: fuera de la ventana de 24 h "
                + "(7010 EC_NO_SESSION)",
            notificacion.Resumen);
        Assert.Equal(escenario.IDConversacion, notificacion.IDConversacion);
        Assert.Equal(escenario.IDMensaje, notificacion.IDMensaje);
        Assert.Equal(
            ClavesDatos7010,
            notificacion.Datos.OrderBy(dato => dato.Orden).Select(dato => dato.Clave));
        Assert.Equal(
            escenario.IDEnvioMensaje.ToString(),
            notificacion.Datos
                .OrderBy(dato => dato.Orden)
                .Single(dato => dato.Clave == "id_envio_mensaje")
                .Valor);
        Assert.Equal(
            "true",
            notificacion.Datos
                .OrderBy(dato => dato.Orden)
                .Single(dato => dato.Clave == "error_permanente")
                .Valor);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task InformeEntrega_Repetido_NoDebeDuplicar(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(
            motor,
            incluirInfobip: true);
        await CrearEscenarioAsync(
            baseDatos,
            EstadoEnvioMensajeConstante.Enviado,
            MessageId);

        IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip> primero =
            await ProcesarAsync(baseDatos, CrearInforme7010(MessageId));
        IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip> segundo =
            await ProcesarAsync(baseDatos, CrearInforme7010(MessageId));

        Assert.True(Assert.Single(primero).Registrado);
        DTOResultadoRecepcionInformeEntregaInfobip repetido = Assert.Single(segundo);
        Assert.True(repetido.Ignorado);
        Assert.False(repetido.Registrado);

        await using MensajeriaContextoPrueba consulta = new(baseDatos);
        Assert.Equal(
            1,
            await consulta.Contexto.Set<DAOInformeEntregaInfobip>().CountAsync());
        Assert.Equal(
            1,
            await consulta.Contexto.NotificacionesAdministrador.CountAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task InformeEntrega_DesconocidoParaPER_DebeGuardarseSinEnlace(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(
            motor,
            incluirInfobip: true);
        (_, _, _, DAOEnvioMensaje envioCreado) = await baseDatos.CrearEnvioPendienteAsync();
        await CambiarEstadoEnvioAsync(
            baseDatos,
            envioCreado.ID,
            EstadoEnvioMensajeConstante.Enviado);
        string messageIdDesconocido = $"desconocido-{Guid.NewGuid():N}";

        IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip> resultados =
            await ProcesarAsync(baseDatos, CrearInforme7010(messageIdDesconocido));

        DTOResultadoRecepcionInformeEntregaInfobip resultado = Assert.Single(resultados);
        Assert.True(resultado.Registrado);
        Assert.Equal("sin_enlace", resultado.Estado);

        await using MensajeriaContextoPrueba consulta = new(baseDatos);
        DAOInformeEntregaInfobip informe = await consulta.Contexto
            .Set<DAOInformeEntregaInfobip>()
            .AsNoTracking()
            .SingleAsync();
        Assert.Equal(messageIdDesconocido, informe.MessageIDInfobip);
        Assert.Null(informe.IDIntentoEnvioMensajeInfobip);

        DAOEnvioMensaje envio = await consulta.Contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == envioCreado.ID);
        Assert.Equal(EstadoEnvioMensajeConstante.Enviado, envio.IDEstadoEnvioMensaje);
        Assert.Empty(await consulta.Contexto.NotificacionesAdministrador
            .AsNoTracking()
            .ToListAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task InformeEntrega_NoRetrocede(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(
            motor,
            incluirInfobip: true);
        EscenarioInforme escenario = await CrearEscenarioAsync(
            baseDatos,
            EstadoEnvioMensajeConstante.Leido,
            MessageId);

        await ProcesarAsync(baseDatos, CrearInformeEntregado(MessageId));

        await using MensajeriaContextoPrueba consulta = new(baseDatos);
        DAOEnvioMensaje envio = await consulta.Contexto.EnviosMensaje
            .AsNoTracking()
            .SingleAsync(envioActual => envioActual.ID == escenario.IDEnvioMensaje);
        Assert.Equal(EstadoEnvioMensajeConstante.Leido, envio.IDEstadoEnvioMensaje);
        Assert.Equal(
            1,
            await consulta.Contexto.Set<DAOInformeEntregaInfobip>().CountAsync());
        Assert.Empty(await consulta.Contexto.NotificacionesAdministrador
            .AsNoTracking()
            .ToListAsync());
    }

    private static async Task<EscenarioInforme> CrearEscenarioAsync(
        BaseDatosPrueba baseDatos,
        string estadoEnvio,
        string messageId)
    {
        (DAOConversacion conversacionCreada, DAOLineaConversacion _,
            DAOMensaje mensaje, DAOEnvioMensaje envio) =
            await baseDatos.CrearEnvioPendienteAsync();

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOEnvioMensaje envioRastreado = await contexto
            .EnviosMensaje
            .SingleAsync(envioActual => envioActual.ID == envio.ID);
        envioRastreado.IDEstadoEnvioMensaje = estadoEnvio;
        DAOIntentoEnvioMensajeInfobip intento = new()
        {
            IDEnvioMensaje = envio.ID,
            NumeroIntento = 1,
            IDEstado = "aceptado",
            MessageIDInfobip = messageId,
            FechaInicio = DateTime.Now,
            FechaFinalizacion = DateTime.Now
        };
        contexto.Set<DAOIntentoEnvioMensajeInfobip>().Add(intento);
        await contexto.SaveChangesAsync();

        return new EscenarioInforme(
            conversacionCreada.ID,
            mensaje.ID,
            envio.ID,
            intento.ID);
    }

    private static async Task CambiarEstadoEnvioAsync(
        BaseDatosPrueba baseDatos,
        long idEnvioMensaje,
        string estado)
    {
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOEnvioMensaje envio = await contexto.EnviosMensaje
            .SingleAsync(envioActual => envioActual.ID == idEnvioMensaje);
        envio.IDEstadoEnvioMensaje = estado;
        await contexto.SaveChangesAsync();
    }

    private static async Task<IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip>>
        ProcesarAsync(
            BaseDatosPrueba baseDatos,
            params DTOInfobipInformeEntrega[] informes)
    {
        return await ProcesarAsync(baseDatos, new TimeProviderInmediatoPrueba(), informes);
    }

    private static async Task<IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip>>
        ProcesarAsync(
            BaseDatosPrueba baseDatos,
            TimeProvider timeProvider,
            params DTOInfobipInformeEntrega[] informes)
    {
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        UnitOfWork unitOfWork = new(contexto);
        RegistroLoggerPrueba registro = new();
        ProcesarInformeEntregaInfobipAplicacion aplicacion = new(
            unitOfWork,
            new RegistroNotificacionAdministrador(unitOfWork),
            timeProvider,
            new LoggerPrueba<ProcesarInformeEntregaInfobipAplicacion>(registro));

        IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip> resultados =
            await aplicacion.EjecutarAsync(informes, CancellationToken.None);
        registro.AssertSinErrores();
        return resultados;
    }

    private static DTOInfobipInformeEntrega CrearInformeEntregado(string messageId)
    {
        return new DTOInfobipInformeEntrega
        {
            BulkId = string.Empty,
            Price = new DTOInfobipMessagePrice
            {
                PricePerMessage = 0,
                Currency = "USD"
            },
            Status = new DTOInfobipEstadoEnvio
            {
                Id = 5,
                GroupId = 3,
                GroupName = "DELIVERED",
                Name = "DELIVERED_TO_HANDSET",
                Description = "Message delivered to handset"
            },
            Error = new DTOInfobipErrorInformeEntrega
            {
                Id = 0,
                Name = "NO_ERROR",
                Description = "No Error",
                GroupId = 0,
                GroupName = "OK",
                Permanent = false
            },
            MessageId = messageId,
            DoneAt = "2026-11-04T20:30:26.000+0000",
            SentAt = "2026-11-04T20:30:24.869+0000",
            MessageCount = 1,
            CallbackData = "prueba3b-ventana",
            To = Destinatario,
            Channel = "WHATSAPP",
            Contact = new DTOInfobipContactProfile
            {
                PhoneNumber = Destinatario,
                UserId = "CO.0000000000000001"
            }
        };
    }

    private static DTOInfobipInformeEntrega CrearInforme7010(string messageId)
    {
        DTOInfobipInformeEntrega informe = CrearInformeEntregado(messageId);
        informe.Status = new DTOInfobipEstadoEnvio
        {
            Id = 9,
            GroupId = 2,
            GroupName = "UNDELIVERABLE",
            Name = "UNDELIVERABLE_NOT_DELIVERED",
            Description = "Message sent not delivered"
        };
        informe.Error = new DTOInfobipErrorInformeEntrega
        {
            Id = 7010,
            Name = "EC_NO_SESSION",
            Description = "No session",
            GroupId = 1,
            GroupName = "HANDSET_ERRORS",
            Permanent = true
        };
        return informe;
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task InformeEntrega_FechasUtc_ConZonaLocalMenosCinco_DebeGuardarHoraLocal(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(
            motor,
            incluirInfobip: true);
        await CrearEscenarioAsync(
            baseDatos,
            EstadoEnvioMensajeConstante.Enviado,
            MessageId);
        TimeZoneInfo zonaMenosCinco = TimeZoneInfo.CreateCustomTimeZone(
            "UTC-05-prueba",
            TimeSpan.FromHours(-5),
            "UTC-05 de prueba",
            "UTC-05 de prueba");

        await ProcesarAsync(
            baseDatos,
            new TimeProviderInmediatoPrueba(zonaHorariaLocal: zonaMenosCinco),
            CrearInformeEntregado(MessageId));

        await using MensajeriaContextoPrueba consulta = new(baseDatos);
        DAOInformeEntregaInfobip informe = await consulta.Contexto
            .Set<DAOInformeEntregaInfobip>()
            .AsNoTracking()
            .SingleAsync();
        Assert.Equal(
            new DateTime(2026, 11, 4, 15, 30, 24, 869, DateTimeKind.Unspecified),
            informe.EnviadoEn);
        Assert.Equal(
            new DateTime(2026, 11, 4, 15, 30, 26, 0, DateTimeKind.Unspecified),
            informe.FinalizadoEn);
    }

    private sealed record EscenarioInforme(
        long IDConversacion,
        long IDMensaje,
        long IDEnvioMensaje,
        long IDIntentoEnvioMensaje);

    /// <summary>Contexto de consulta con la configuracion de la base de prueba.</summary>
    private sealed class MensajeriaContextoPrueba : IAsyncDisposable
    {
        public MensajeriaContextoPrueba(BaseDatosPrueba baseDatos)
        {
            Contexto = baseDatos.CrearContexto();
        }

        public MensajeriaContextoDB Contexto { get; }

        public ValueTask DisposeAsync()
        {
            return Contexto.DisposeAsync();
        }
    }
}
