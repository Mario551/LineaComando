using AplicacionTest.Infraestructura;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

namespace AplicacionTest;

public class RegistrarMensajeEntranteAplicacionTest
{
    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_MensajeNuevo_DebePersistirMensajeYCrearProcesamientoPendiente(MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(cuenta, "externo-entrada-1");

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(solicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMensaje mensaje = await contexto.Mensajes.SingleAsync();
        DAOProcesamientoInternoMensaje procesamiento = await contexto.ProcesamientosInternosMensaje.SingleAsync();

        Assert.True(respuesta.Registrado);
        Assert.Equal(mensaje.ID, respuesta.IDMensaje);
        Assert.Equal(procesamiento.ID, respuesta.IDProcesamientoInternoMensaje);
        Assert.Equal("entrada", mensaje.IDDireccionMensaje);
        Assert.Equal("texto", mensaje.IDTipoMensaje);
        Assert.Equal("pendiente", procesamiento.IDEstadoProcesamientoInternoMensaje);
        Assert.Equal("orquestar_entrada", procesamiento.IDTipoProcesamientoInternoMensaje);
        Assert.Equal(1, await contexto.Conversaciones.CountAsync());
        Assert.Equal(1, await contexto.LineasConversacion.CountAsync());
        Assert.Equal(1, await contexto.ParticipantesConversacion.CountAsync());
        Assert.Equal(1, await contexto.ConversacionesParticipantes.CountAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_MensajeDuplicado_NoDebeDuplicarMensajeNiProcesamiento(MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(cuenta, "externo-duplicado-1");

        DTORegistrarMensajeEntranteRespuesta primeraRespuesta = await aplicacion.EjecutarAsync(solicitud, CancellationToken.None);
        DTORegistrarMensajeEntranteRespuesta segundaRespuesta = await aplicacion.EjecutarAsync(solicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();

        Assert.True(primeraRespuesta.Registrado);
        Assert.False(segundaRespuesta.Registrado);
        Assert.Equal(primeraRespuesta.IDMensaje, segundaRespuesta.IDMensaje);
        Assert.Equal(primeraRespuesta.IDProcesamientoInternoMensaje, segundaRespuesta.IDProcesamientoInternoMensaje);
        Assert.Equal(1, await contexto.Mensajes.CountAsync());
        Assert.Equal(1, await contexto.ProcesamientosInternosMensaje.CountAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_MensajeMultimedia_DebeRegistrarReferenciaDeArchivo(MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(cuenta, "externo-multimedia-1");

        solicitud.Mensaje.Archivos.Add(new DTOArchivoMensaje
        {
            TipoContenido = "image/png",
            UbicacionArchivo = "s3://mensajes/imagen.png",
            ProveedorAlmacenamiento = "s3"
        });

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(solicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();

        Assert.True(respuesta.Registrado);
        Assert.Equal(respuesta.IDMensaje, archivo.IDMensaje);
        Assert.Equal("image/png", archivo.IDTipoContenidoArchivo);
        Assert.Equal("s3://mensajes/imagen.png", archivo.UbicacionArchivo);
        Assert.Equal("s3", archivo.ProveedorAlmacenamiento);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_ArchivoDocx_NoDebeViolarFK(MotorBaseDatosPrueba motor)
    {
        const string mimeDocx =
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(cuenta, "externo-docx-1");

        solicitud.Mensaje.Archivos.Add(new DTOArchivoMensaje
        {
            TipoContenido = mimeDocx,
            UbicacionArchivo = "https://api.infobip.com/whatsapp/1/senders/34600/media/abc123",
            ProveedorAlmacenamiento = "infobip"
        });

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOArchivoMensaje archivo = await contexto.ArchivosMensaje.SingleAsync();

        Assert.True(respuesta.Registrado);
        Assert.Equal(respuesta.IDMensaje, archivo.IDMensaje);
        Assert.Equal(mimeDocx, archivo.IDTipoContenidoArchivo);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_LineaActivaDentroDelUmbral_DebeReutilizarLinea(MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion primeraAplicacion = CrearAplicacion(baseDatos, TimeSpan.FromHours(1));
        DTORegistrarMensajeEntranteSolicitud primeraSolicitud = CrearSolicitud(cuenta, "externo-linea-vigente-1");
        DTORegistrarMensajeEntranteRespuesta primeraRespuesta = await primeraAplicacion.EjecutarAsync(primeraSolicitud, CancellationToken.None);

        await CambiarFechaUltimaActividadLineaAsync(baseDatos, primeraRespuesta.IDLineaConversacion, DateTime.Now.AddMinutes(-15));

        IRegistrarMensajeEntranteAplicacion segundaAplicacion = CrearAplicacion(baseDatos, TimeSpan.FromHours(1));
        DTORegistrarMensajeEntranteSolicitud segundaSolicitud = CrearSolicitud(cuenta, "externo-linea-vigente-2");
        DTORegistrarMensajeEntranteRespuesta segundaRespuesta = await segundaAplicacion.EjecutarAsync(segundaSolicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();

        Assert.Equal(primeraRespuesta.IDLineaConversacion, segundaRespuesta.IDLineaConversacion);
        Assert.Equal(1, await contexto.LineasConversacion.CountAsync());
        Assert.Equal(1, await contexto.LineasConversacion.CountAsync(lineaActual => lineaActual.Activa));
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_LineaActivaFueraDelUmbral_DebeInactivarLineaAnteriorYCrearNueva(MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion primeraAplicacion = CrearAplicacion(baseDatos, TimeSpan.FromMinutes(30));
        DTORegistrarMensajeEntranteSolicitud primeraSolicitud = CrearSolicitud(cuenta, "externo-linea-antigua-1");
        DTORegistrarMensajeEntranteRespuesta primeraRespuesta = await primeraAplicacion.EjecutarAsync(primeraSolicitud, CancellationToken.None);

        await CambiarFechaUltimaActividadLineaAsync(baseDatos, primeraRespuesta.IDLineaConversacion, DateTime.Now.AddHours(-2));

        IRegistrarMensajeEntranteAplicacion segundaAplicacion = CrearAplicacion(baseDatos, TimeSpan.FromMinutes(30));
        DTORegistrarMensajeEntranteSolicitud segundaSolicitud = CrearSolicitud(cuenta, "externo-linea-antigua-2");
        DTORegistrarMensajeEntranteRespuesta segundaRespuesta = await segundaAplicacion.EjecutarAsync(segundaSolicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOLineaConversacion lineaAnterior = await contexto.LineasConversacion.SingleAsync(lineaActual => lineaActual.ID == primeraRespuesta.IDLineaConversacion);
        DAOLineaConversacion lineaNueva = await contexto.LineasConversacion.SingleAsync(lineaActual => lineaActual.ID == segundaRespuesta.IDLineaConversacion);

        Assert.NotEqual(primeraRespuesta.IDLineaConversacion, segundaRespuesta.IDLineaConversacion);
        Assert.False(lineaAnterior.Activa);
        Assert.True(lineaNueva.Activa);
        Assert.Equal(2, await contexto.LineasConversacion.CountAsync());
        Assert.Equal(1, await contexto.LineasConversacion.CountAsync(lineaActual => lineaActual.Activa));
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_NoSoportado_DebeNotificarSinOrquestar(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitudNoSoportada(
            cuenta,
            "externo-no-soportado-1");

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMensaje mensaje = await contexto.Mensajes.SingleAsync();
        DAONotificacionAdministrador notificacion = await contexto
            .NotificacionesAdministrador
            .AsNoTracking()
            .Include(notificacionActual => notificacionActual.Datos)
            .SingleAsync();

        Assert.True(respuesta.Registrado);
        Assert.Null(respuesta.IDProcesamientoInternoMensaje);
        Assert.Equal(notificacion.ID, respuesta.IDNotificacionAdministrador);
        Assert.Equal(mensaje.ID, respuesta.IDMensaje);
        Assert.Equal(0, await contexto.ProcesamientosInternosMensaje.CountAsync());
        Assert.Equal("no_soportado", mensaje.IDTipoMensaje);
        Assert.Equal(mensaje.ID, notificacion.IDMensaje);
        Assert.Equal(respuesta.IDConversacion, notificacion.IDConversacion);
        Assert.Equal("mensaje_no_soportado", notificacion.IDTipoNotificacionAdministrador);
        Assert.Equal("pendiente", notificacion.IDEstadoNotificacionAdministrador);
        Assert.Equal(
            $"Mensaje no soportado (UNSUPPORTED) de +34600111222 en la conversación {respuesta.IDConversacion}",
            notificacion.Resumen);

        List<DAODatoNotificacionAdministrador> datos = notificacion.Datos
            .OrderBy(dato => dato.Orden)
            .ToList();

        Assert.Equal(
            [
                "id_mensaje",
                "id_conversacion",
                "id_linea_conversacion",
                "remitente",
                "fecha_recepcion",
                "identificador_externo_mensaje",
                "aviso",
                "proveedor",
                "tipo_proveedor",
                "motivo",
                "nombre_remitente",
                "destinatario",
                "id_recepcion_infobip"
            ],
            datos.Select(dato => dato.Clave));

        Assert.Equal(Enumerable.Range(0, datos.Count), datos.Select(dato => dato.Orden));
        Assert.Equal(
            mensaje.ID.ToString(CultureInfo.InvariantCulture),
            Valor(datos, "id_mensaje"));
        Assert.Equal(
            respuesta.IDConversacion.ToString(CultureInfo.InvariantCulture),
            Valor(datos, "id_conversacion"));
        Assert.Equal(
            respuesta.IDLineaConversacion.ToString(CultureInfo.InvariantCulture),
            Valor(datos, "id_linea_conversacion"));
        Assert.Equal("+34600111222", Valor(datos, "remitente"));
        Assert.Equal(
            mensaje.FechaMensaje.ToString("O", CultureInfo.InvariantCulture),
            Valor(datos, "fecha_recepcion"));
        Assert.Equal(
            "externo-no-soportado-1",
            Valor(datos, "identificador_externo_mensaje"));
        Assert.Equal("Aviso: tipo de mensaje no soportado", Valor(datos, "aviso"));
        Assert.Equal("Infobip", Valor(datos, "proveedor"));
        Assert.Equal("UNSUPPORTED", Valor(datos, "tipo_proveedor"));
        Assert.Equal("tipo_no_soportado", Valor(datos, "motivo"));
        Assert.Equal("Cliente", Valor(datos, "nombre_remitente"));
        Assert.Equal("+34600111222", Valor(datos, "destinatario"));
        Assert.Equal("recepcion-123", Valor(datos, "id_recepcion_infobip"));
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_FallaNotificacion_NoDebeDejarMensaje(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            registroNotificacionAdministrador: new RegistroNotificacionAdministradorFallido());
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitudNoSoportada(
            cuenta,
            "externo-no-soportado-fallo-1");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => aplicacion.EjecutarAsync(solicitud, CancellationToken.None));

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        Assert.Equal(0, await contexto.Mensajes.CountAsync());
        Assert.Equal(0, await contexto.NotificacionesAdministrador.CountAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_NoSoportadoDuplicado_NoDebeNotificarDosVeces(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitudNoSoportada(
            cuenta,
            "externo-no-soportado-duplicado-1");

        DTORegistrarMensajeEntranteRespuesta primeraRespuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);
        DTORegistrarMensajeEntranteRespuesta segundaRespuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();

        Assert.True(primeraRespuesta.Registrado);
        Assert.False(segundaRespuesta.Registrado);
        Assert.Null(segundaRespuesta.IDProcesamientoInternoMensaje);
        Assert.Equal(primeraRespuesta.IDMensaje, segundaRespuesta.IDMensaje);
        Assert.Equal(1, await contexto.Mensajes.CountAsync());
        Assert.Equal(1, await contexto.NotificacionesAdministrador.CountAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_TextoTrasNoSoportado_DebeOrquestarSoloElTexto(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteRespuesta respuestaNoSoportado = await aplicacion.EjecutarAsync(
            CrearSolicitudNoSoportada(cuenta, "externo-texto-tras-no-soportado-1"),
            CancellationToken.None);
        DTORegistrarMensajeEntranteRespuesta respuestaTexto = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuenta, "externo-texto-tras-no-soportado-2"),
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOProcesamientoInternoMensaje procesamiento = await contexto
            .ProcesamientosInternosMensaje
            .SingleAsync();

        Assert.Null(respuestaNoSoportado.IDProcesamientoInternoMensaje);
        Assert.NotNull(respuestaTexto.IDProcesamientoInternoMensaje);
        Assert.Equal(respuestaTexto.IDMensaje, procesamiento.IDMensaje);
        Assert.Equal(1, await contexto.NotificacionesAdministrador.CountAsync());
    }

    private static IRegistrarMensajeEntranteAplicacion CrearAplicacion(
        BaseDatosPrueba baseDatos,
        TimeSpan? tiempoMaximoInactividad = null,
        IRegistroNotificacionAdministrador? registroNotificacionAdministrador = null)
    {
        MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        UnitOfWork unitOfWork = new(contexto);
        ConfiguracionLineaConversacion configuracion = new()
        {
            TiempoMaximoInactividad = tiempoMaximoInactividad ?? TimeSpan.FromHours(24)
        };

        return new RegistrarMensajeEntranteAplicacion(
            unitOfWork,
            configuracion,
            registroNotificacionAdministrador ?? new RegistroNotificacionAdministrador(unitOfWork),
            new LoggerPrueba<RegistrarMensajeEntranteAplicacion>(new RegistroLoggerPrueba()));
    }

    private static async Task CambiarFechaUltimaActividadLineaAsync(
        BaseDatosPrueba baseDatos,
        long idLineaConversacion,
        DateTime fechaUltimaActividad)
    {
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOLineaConversacion linea = await contexto.LineasConversacion.SingleAsync(
            lineaActual => lineaActual.ID == idLineaConversacion);

        linea.FechaUltimaActividad = fechaUltimaActividad;
        await contexto.SaveChangesAsync();
    }

    private static DTORegistrarMensajeEntranteSolicitud CrearSolicitud(string cuenta, string identificadorExternoMensaje)
    {
        return new DTORegistrarMensajeEntranteSolicitud
        {
            Mensaje = new DTOMensajeEntrante
            {
                Canal = "whatsapp",
                Cuenta = cuenta,
                IdentificadorParticipante = "3001234567",
                TipoParticipante = "telefono",
                TipoMensaje = "texto",
                TelefonoOrigen = "3001234567",
                TelefonoDestino = "6011234567",
                Contenido = "hola",
                IdentificadorExternoMensaje = identificadorExternoMensaje,
                FechaMensaje = DateTime.Now
            }
        };
    }

    private static DTORegistrarMensajeEntranteSolicitud CrearSolicitudNoSoportada(
        string cuenta,
        string identificadorExternoMensaje)
    {
        return new DTORegistrarMensajeEntranteSolicitud
        {
            Mensaje = new DTOMensajeEntrante
            {
                Canal = "whatsapp",
                Cuenta = cuenta,
                IdentificadorParticipante = "+34600111222",
                TipoParticipante = "telefono",
                TipoMensaje = "no_soportado",
                TelefonoOrigen = "+34600111222",
                TelefonoDestino = "6011234567",
                Contenido = "Aviso: tipo de mensaje no soportado",
                IdentificadorExternoMensaje = identificadorExternoMensaje,
                FechaMensaje = new DateTime(2026, 10, 29, 10, 30, 0, DateTimeKind.Unspecified),
                DatosProveedor =
                [
                    new DTODatoProveedor { Clave = "proveedor", Valor = "Infobip" },
                    new DTODatoProveedor { Clave = "tipo_proveedor", Valor = "UNSUPPORTED" },
                    new DTODatoProveedor { Clave = "motivo", Valor = "tipo_no_soportado" },
                    new DTODatoProveedor { Clave = "nombre_remitente", Valor = "Cliente" },
                    new DTODatoProveedor { Clave = "destinatario", Valor = "+34600111222" },
                    new DTODatoProveedor { Clave = "id_recepcion_infobip", Valor = "recepcion-123" }
                ]
            }
        };
    }

    private static string Valor(
        IReadOnlyList<DAODatoNotificacionAdministrador> datos,
        string clave)
    {
        return datos.Single(dato => dato.Clave == clave).Valor;
    }

    private sealed class RegistroNotificacionAdministradorFallido
        : IRegistroNotificacionAdministrador
    {
        public Task<long> RegistrarAsync(
            SolicitudRegistroNotificacionAdministrador solicitud,
            CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Fallo simulado al registrar la notificacion.");
        }
    }
}
