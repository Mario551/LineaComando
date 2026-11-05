using AplicacionTest.Fakes;
using AplicacionTest.Infraestructura;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.API.Canal;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Core.Constante;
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
    public async Task RegistrarMensajeEntrante_ArchivoInfobip_DebeQuedarPendiente(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        ObtencionArchivoCanalFalso obtencion = new(
            "infobip",
            new ContenidoArchivoCanal { Contenido = [] });
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            obtencionesArchivo: [obtencion]);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(
            cuenta,
            "externo-infobip-pendiente-1");

        solicitud.Mensaje.Archivos.Add(new DTOArchivoMensaje
        {
            TipoContenido = "image/jpeg",
            UbicacionArchivo = "https://api.infobip.com/whatsapp/1/senders/34600/media/abc123",
            ProveedorAlmacenamiento = "infobip"
        });
        solicitud.Mensaje.Archivos.Add(new DTOArchivoMensaje
        {
            TipoContenido = "image/png",
            UbicacionArchivo = "s3://mensajes/imagen.png",
            ProveedorAlmacenamiento = "s3"
        });

        await aplicacion.EjecutarAsync(solicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOArchivoMensaje> archivos = await contexto.ArchivosMensaje
            .OrderBy(archivoActual => archivoActual.ID)
            .ToListAsync();

        Assert.Equal(2, archivos.Count);
        Assert.Equal(EstadoPreparacionArchivoConstante.Pendiente, archivos[0].IDEstadoPreparacionArchivo);
        Assert.Equal(EstadoPreparacionArchivoConstante.NoRequerido, archivos[1].IDEstadoPreparacionArchivo);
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

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_ContextIdPropio_DebeResolverReferido(
        MotorBaseDatosPrueba motor)
    {
        const string identificadorSaliente = "555813d1-3c0c-455c-b8e4-f1d0927b3144";

        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteRespuesta primeraRespuesta = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuenta, "externo-referido-1"),
            CancellationToken.None);
        long idMensajeSaliente = await CrearMensajeSalienteAsync(
            baseDatos,
            primeraRespuesta.IDLineaConversacion,
            identificadorSaliente);

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuenta, "externo-referido-2", identificadorSaliente),
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMensaje mensaje = await contexto.Mensajes
            .SingleAsync(mensajeActual => mensajeActual.ID == respuesta.IDMensaje);

        Assert.True(respuesta.Registrado);
        Assert.Equal(idMensajeSaliente, mensaje.IDMensajeReferido);
        Assert.Equal(identificadorSaliente, mensaje.IdentificadorExternoMensajeReferido);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_ContextIdDeOtraConversacion_NoDebeResolver(
        MotorBaseDatosPrueba motor)
    {
        const string identificadorSaliente = "555813d1-3c0c-455c-b8e4-f1d0927b3144";

        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuentaOrigen = $"cuenta_{Guid.NewGuid():N}";
        string cuentaDestino = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuentaOrigen);
        await baseDatos.CrearCuentaCanalAsync(cuentaDestino);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteRespuesta respuestaOrigen = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuentaOrigen, "externo-otra-conversacion-1"),
            CancellationToken.None);
        await CrearMensajeSalienteAsync(
            baseDatos,
            respuestaOrigen.IDLineaConversacion,
            identificadorSaliente);

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuentaDestino, "externo-otra-conversacion-2", identificadorSaliente),
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMensaje mensaje = await contexto.Mensajes
            .SingleAsync(mensajeActual => mensajeActual.ID == respuesta.IDMensaje);

        Assert.True(respuesta.Registrado);
        Assert.Null(mensaje.IDMensajeReferido);
        Assert.Equal(identificadorSaliente, mensaje.IdentificadorExternoMensajeReferido);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_ContextIdDesconocido_DebeConservarExterno(
        MotorBaseDatosPrueba motor)
    {
        const string identificadorDesconocido = "555813d1-3c0c-455c-b8e4-f1d0927b3144";

        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuenta, "externo-desconocido-1", identificadorDesconocido),
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMensaje mensaje = await contexto.Mensajes
            .SingleAsync(mensajeActual => mensajeActual.ID == respuesta.IDMensaje);

        Assert.True(respuesta.Registrado);
        Assert.Null(mensaje.IDMensajeReferido);
        Assert.Equal(identificadorDesconocido, mensaje.IdentificadorExternoMensajeReferido);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_IdentificadorIgualAUnSaliente_NoEsDuplicado(
        MotorBaseDatosPrueba motor)
    {
        const string identificadorCompartido = "555813d1-3c0c-455c-b8e4-f1d0927b3144";

        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteRespuesta primeraRespuesta = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuenta, "externo-duplicado-saliente-1"),
            CancellationToken.None);
        await CrearMensajeSalienteAsync(
            baseDatos,
            primeraRespuesta.IDLineaConversacion,
            identificadorCompartido);

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuenta, identificadorCompartido),
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMensaje mensaje = await contexto.Mensajes
            .SingleAsync(mensajeActual => mensajeActual.ID == respuesta.IDMensaje);

        Assert.True(respuesta.Registrado);
        Assert.Equal(identificadorCompartido, mensaje.IdentificadorExternoMensaje);
        Assert.Equal(2, await contexto.Mensajes.CountAsync(
            mensajeActual => mensajeActual.IdentificadorExternoMensaje == identificadorCompartido));
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_Contacto_DebeGuardarDatosYDirecciones(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(cuenta, "externo-contacto-1");
        solicitud.Mensaje.TipoMensaje = "contacto";
        solicitud.Mensaje.Contactos =
        [
            new DTOContactoMensaje
            {
                Orden = 1,
                NombreFormateado = "Ana Perez",
                Nombres = "Ana",
                Apellidos = "Perez",
                Organizacion = "PER",
                Departamento = "Ventas",
                Cargo = "Gerente",
                FechaNacimiento = new DateOnly(1990, 5, 4),
                Datos =
                [
                    new DTODatoContactoMensaje
                    {
                        Tipo = "telefono",
                        Orden = 1,
                        Etiqueta = "CEL",
                        Valor = "+34600111222",
                        IdentificadorWhatsApp = "wa-ana"
                    },
                    new DTODatoContactoMensaje
                    {
                        Tipo = "email",
                        Orden = 2,
                        Etiqueta = "WORK",
                        Valor = "ana@example.com"
                    }
                ],
                Direcciones =
                [
                    new DTODireccionContactoMensaje
                    {
                        Orden = 1,
                        Etiqueta = "WORK",
                        Calle = "Calle Mayor 1",
                        Ciudad = "Madrid",
                        DepartamentoEstado = "Madrid",
                        CodigoPostal = "28001",
                        Pais = "Espana",
                        CodigoPais = "ES"
                    }
                ]
            },
            new DTOContactoMensaje
            {
                Orden = 2,
                Nombres = "Luis",
                Datos =
                [
                    new DTODatoContactoMensaje
                    {
                        Tipo = "url",
                        Orden = 1,
                        Valor = "https://example.com/luis"
                    }
                ]
            }
        ];

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOContacto> contactos = await contexto.Contactos
            .Include(contacto => contacto.Datos)
            .Include(contacto => contacto.Direcciones)
            .OrderBy(contacto => contacto.Orden)
            .ToListAsync();

        Assert.True(respuesta.Registrado);
        Assert.Equal(2, contactos.Count);
        Assert.All(contactos, contacto => Assert.Equal(respuesta.IDMensaje, contacto.IDMensaje));
        Assert.Equal("Ana Perez", contactos[0].NombreFormateado);
        Assert.Equal(new DateOnly(1990, 5, 4), contactos[0].FechaNacimiento);
        Assert.Equal(["telefono", "email"], contactos[0].Datos.OrderBy(dato => dato.Orden).Select(dato => dato.IDTipoDatoContacto));
        Assert.Equal("wa-ana", contactos[0].Datos.Single(dato => dato.IDTipoDatoContacto == "telefono").IdentificadorWhatsapp);
        DAODireccionContacto direccion = Assert.Single(contactos[0].Direcciones);
        Assert.Equal("Calle Mayor 1", direccion.Calle);
        Assert.Equal("28001", direccion.CodigoPostal);
        Assert.Equal("url", Assert.Single(contactos[1].Datos).IDTipoDatoContacto);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_RespuestaInteractiva_DebeGuardarse(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(
            cuenta,
            "externo-respuesta-interactiva-1");
        solicitud.Mensaje.TipoMensaje = "respuesta_interactiva";
        solicitud.Mensaje.RespuestaInteractiva = new DTORespuestaInteractivaMensaje
        {
            IdentificadorOpcion = "opcion-1",
            TituloOpcion = "Si",
            DescripcionOpcion = "Confirmar la cita"
        };

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAORespuestaInteractivaMensaje guardada =
            await contexto.RespuestasInteractivasMensaje.SingleAsync();

        Assert.Equal(respuesta.IDMensaje, guardada.IDMensaje);
        Assert.Equal("opcion-1", guardada.IdentificadorOpcion);
        Assert.Equal("Si", guardada.TituloOpcion);
        Assert.Equal("Confirmar la cita", guardada.DescripcionOpcion);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_OpcionExistente_DebeResolverOpcion(
        MotorBaseDatosPrueba motor)
    {
        const string identificadorSaliente = "saliente-botones-opcion-existente";

        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteRespuesta mensajeInicial = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuenta, "externo-opcion-existente-1"),
            CancellationToken.None);
        (DAOMensaje mensajeSaliente, List<DAOOpcionMensaje> opciones) =
            await CrearMensajeSalienteInteractivoAsync(
                baseDatos,
                mensajeInicial.IDLineaConversacion,
                identificadorSaliente,
                ("confirmar", "Confirmar"),
                ("cancelar", "Cancelar"));
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(
            cuenta,
            "externo-opcion-existente-2",
            identificadorSaliente);
        solicitud.Mensaje.TipoMensaje = "respuesta_interactiva";
        solicitud.Mensaje.RespuestaInteractiva = new DTORespuestaInteractivaMensaje
        {
            IdentificadorOpcion = "confirmar",
            TituloOpcion = "Confirmar"
        };

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAORespuestaInteractivaMensaje guardada =
            await contexto.RespuestasInteractivasMensaje.SingleAsync();
        DAOOpcionMensaje opcionEsperada = opciones.Single(opcion => opcion.Identificador == "confirmar");
        DAOMensaje mensajeGuardado = await contexto.Mensajes
            .SingleAsync(mensajeActual => mensajeActual.ID == respuesta.IDMensaje);

        Assert.Equal(mensajeSaliente.ID, mensajeGuardado.IDMensajeReferido);
        Assert.Equal(opcionEsperada.ID, guardada.IDOpcionMensaje);
        Assert.Equal("confirmar", guardada.IdentificadorOpcion);
        Assert.Equal("Confirmar", guardada.TituloOpcion);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_OpcionInexistente_DebeDejarNula(
        MotorBaseDatosPrueba motor)
    {
        const string identificadorSaliente = "saliente-botones-opcion-inexistente";

        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteRespuesta mensajeInicial = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuenta, "externo-opcion-inexistente-1"),
            CancellationToken.None);
        await CrearMensajeSalienteInteractivoAsync(
            baseDatos,
            mensajeInicial.IDLineaConversacion,
            identificadorSaliente,
            ("confirmar", "Confirmar"));
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(
            cuenta,
            "externo-opcion-inexistente-2",
            identificadorSaliente);
        solicitud.Mensaje.TipoMensaje = "respuesta_interactiva";
        solicitud.Mensaje.RespuestaInteractiva = new DTORespuestaInteractivaMensaje
        {
            IdentificadorOpcion = "no-existe",
            TituloOpcion = "Otra"
        };

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAORespuestaInteractivaMensaje guardada =
            await contexto.RespuestasInteractivasMensaje.SingleAsync();

        Assert.Equal(respuesta.IDMensaje, guardada.IDMensaje);
        Assert.Null(guardada.IDOpcionMensaje);
        Assert.Equal("no-existe", guardada.IdentificadorOpcion);
        Assert.Equal("Otra", guardada.TituloOpcion);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_Formulario_DebeGuardarCampos(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(cuenta, "externo-formulario-1");
        solicitud.Mensaje.TipoMensaje = "formulario";
        solicitud.Mensaje.CamposFormulario =
        [
            new DTOCampoFormularioMensaje { Orden = 1, Ruta = "nombre", Valor = "Ana" },
            new DTOCampoFormularioMensaje { Orden = 2, Ruta = "direccion.ciudad", Valor = "Madrid" },
            new DTOCampoFormularioMensaje { Orden = 3, Ruta = "items[0].cantidad", Valor = "2" }
        ];

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOCampoFormularioMensaje> campos = await contexto.CamposFormularioMensaje
            .OrderBy(campo => campo.Orden)
            .ToListAsync();

        Assert.Equal(3, campos.Count);
        Assert.All(campos, campo => Assert.Equal(respuesta.IDMensaje, campo.IDMensaje));
        Assert.Equal(["nombre", "direccion.ciudad", "items[0].cantidad"], campos.Select(campo => campo.Ruta));
        Assert.Equal(["Ana", "Madrid", "2"], campos.Select(campo => campo.Valor));
        Assert.Equal([1, 2, 3], campos.Select(campo => campo.Orden));
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_Pedido_DebeGuardarProductos(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(cuenta, "externo-pedido-1");
        solicitud.Mensaje.TipoMensaje = "pedido";
        solicitud.Mensaje.Pedido = new DTOPedidoMensaje
        {
            IdentificadorCatalogo = "catalogo-1",
            Productos =
            [
                new DTOProductoPedidoMensaje
                {
                    Orden = 1,
                    IdentificadorProducto = "producto-1",
                    Cantidad = 2,
                    PrecioUnitario = 12.3456m,
                    Moneda = "EUR"
                },
                new DTOProductoPedidoMensaje
                {
                    Orden = 2,
                    IdentificadorProducto = "producto-2",
                    Cantidad = 1,
                    PrecioUnitario = 0.0100m,
                    Moneda = "USD"
                }
            ]
        };

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOPedidoMensaje pedido = await contexto.PedidosMensaje
            .Include(pedidoActual => pedidoActual.Productos)
            .SingleAsync();
        List<DAOProductoPedidoMensaje> productos = pedido.Productos
            .OrderBy(producto => producto.Orden)
            .ToList();

        Assert.Equal(respuesta.IDMensaje, pedido.IDMensaje);
        Assert.Equal("catalogo-1", pedido.IdentificadorCatalogo);
        Assert.Equal(2, productos.Count);
        Assert.Equal(["producto-1", "producto-2"], productos.Select(producto => producto.IdentificadorProducto));
        Assert.Equal(12.3456m, productos[0].PrecioUnitario);
        Assert.Equal(0.0100m, productos[1].PrecioUnitario);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_ConfirmacionPago_DebeGuardarse(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(
            cuenta,
            "externo-confirmacion-pago-1");
        solicitud.Mensaje.TipoMensaje = "confirmacion_pago";
        solicitud.Mensaje.ConfirmacionPago = new DTOConfirmacionPagoMensaje
        {
            Referencia = "ref-1",
            IdentificadorPago = "pago-1",
            Estado = "capturado",
            Importe = 123.4567m,
            Moneda = "EUR",
            IdentificadorTransaccion = "tx-1",
            TipoTransaccion = "pago"
        };

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOConfirmacionPagoMensaje confirmacion =
            await contexto.ConfirmacionesPagoMensaje.SingleAsync();

        Assert.Equal(respuesta.IDMensaje, confirmacion.IDMensaje);
        Assert.Equal("ref-1", confirmacion.Referencia);
        Assert.Equal(123.4567m, confirmacion.Importe);
        Assert.Equal("EUR", confirmacion.Moneda);
        Assert.Equal("tx-1", confirmacion.IdentificadorTransaccion);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_PermisoLlamada_DebeGuardarse(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(cuenta, "externo-permiso-llamada-1");
        solicitud.Mensaje.TipoMensaje = "permiso_llamada";
        DateTime fechaExpiracion = new(2026, 11, 5, 10, 30, 0, DateTimeKind.Unspecified);
        solicitud.Mensaje.PermisoLlamada = new DTOPermisoLlamadaMensaje
        {
            Respuesta = "accept",
            FechaExpiracion = fechaExpiracion
        };

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOPermisoLlamadaMensaje permiso = await contexto.PermisosLlamadaMensaje.SingleAsync();

        Assert.Equal(respuesta.IDMensaje, permiso.IDMensaje);
        Assert.Equal("accept", permiso.Respuesta);
        Assert.Equal(fechaExpiracion, permiso.FechaExpiracion);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_Autenticacion_DebeGuardarse(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(cuenta, "externo-autenticacion-1");
        solicitud.Mensaje.TipoMensaje = "autenticacion";
        solicitud.Mensaje.Autenticacion = new DTOAutenticacionMensaje
        {
            Estado = "aprobado",
            HashPasskey = "hash-passkey-1"
        };

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOAutenticacionMensaje autenticacion = await contexto.AutenticacionesMensaje.SingleAsync();

        Assert.Equal(respuesta.IDMensaje, autenticacion.IDMensaje);
        Assert.Equal("aprobado", autenticacion.Estado);
        Assert.Equal("hash-passkey-1", autenticacion.HashPasskey);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_Reaccion_NoDebeOrquestarNiNotificar(
        MotorBaseDatosPrueba motor)
    {
        const string identificadorSaliente = "555813d1-3c0c-455c-b8e4-f1d0927b3144";

        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteRespuesta respuestaTexto = await aplicacion.EjecutarAsync(
            CrearSolicitud(cuenta, "externo-reaccion-texto-1"),
            CancellationToken.None);
        long idMensajeSaliente = await CrearMensajeSalienteAsync(
            baseDatos,
            respuestaTexto.IDLineaConversacion,
            identificadorSaliente);

        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(
            cuenta,
            "externo-reaccion-1",
            identificadorSaliente);
        solicitud.Mensaje.TipoMensaje = "reaccion";
        solicitud.Mensaje.Contenido = "👍";

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMensaje mensaje = await contexto.Mensajes
            .SingleAsync(mensajeActual => mensajeActual.ID == respuesta.IDMensaje);

        Assert.True(respuesta.Registrado);
        Assert.Null(respuesta.IDProcesamientoInternoMensaje);
        Assert.Null(respuesta.IDNotificacionAdministrador);
        Assert.Equal("reaccion", mensaje.IDTipoMensaje);
        Assert.Equal("👍", mensaje.Contenido);
        Assert.Equal(idMensajeSaliente, mensaje.IDMensajeReferido);
        Assert.Equal(identificadorSaliente, mensaje.IdentificadorExternoMensajeReferido);
        Assert.Equal(1, await contexto.ProcesamientosInternosMensaje.CountAsync());
        Assert.Equal(0, await contexto.ProcesamientosInternosMensaje.CountAsync(
            procesamiento => procesamiento.IDMensaje == respuesta.IDMensaje));
        Assert.Equal(0, await contexto.NotificacionesAdministrador.CountAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_ReaccionConOrquestarReacciones_DebeOrquestar(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(
            baseDatos,
            configuracionTiposMensajeEntrada: new ConfiguracionTiposMensajeEntrada
            {
                OrquestarReacciones = true
            });
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(
            cuenta,
            "externo-reaccion-orquestar-1");
        solicitud.Mensaje.TipoMensaje = "reaccion";
        solicitud.Mensaje.Contenido = "👍";

        DTORegistrarMensajeEntranteRespuesta respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOProcesamientoInternoMensaje procesamiento =
            await contexto.ProcesamientosInternosMensaje.SingleAsync();

        Assert.True(respuesta.Registrado);
        Assert.NotNull(respuesta.IDProcesamientoInternoMensaje);
        Assert.Equal(procesamiento.ID, respuesta.IDProcesamientoInternoMensaje);
        Assert.Equal(respuesta.IDMensaje, procesamiento.IDMensaje);
        Assert.Equal(
            "orquestar_entrada",
            procesamiento.IDTipoProcesamientoInternoMensaje);
        Assert.Null(respuesta.IDNotificacionAdministrador);
        Assert.Equal(0, await contexto.NotificacionesAdministrador.CountAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeEntrante_FallaDatoNuevo_NoDebeDejarMensaje(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        string cuenta = $"cuenta_{Guid.NewGuid():N}";
        await baseDatos.CrearCuentaCanalAsync(cuenta);
        IRegistrarMensajeEntranteAplicacion aplicacion = CrearAplicacion(baseDatos);
        DTORegistrarMensajeEntranteSolicitud solicitud = CrearSolicitud(cuenta, "externo-fallo-contacto-1");
        solicitud.Mensaje.TipoMensaje = "contacto";
        solicitud.Mensaje.Contactos =
        [
            new DTOContactoMensaje { Orden = 1, Nombres = "Primero" },
            new DTOContactoMensaje { Orden = 1, Nombres = "Duplicado" }
        ];

        await Assert.ThrowsAsync<DbUpdateException>(
            () => aplicacion.EjecutarAsync(solicitud, CancellationToken.None));

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        Assert.Equal(0, await contexto.Mensajes.CountAsync());
        Assert.Equal(0, await contexto.Contactos.CountAsync());
        Assert.Equal(0, await contexto.ProcesamientosInternosMensaje.CountAsync());
    }

    private static async Task<long> CrearMensajeSalienteAsync(
        BaseDatosPrueba baseDatos,
        long idLineaConversacion,
        string identificadorExternoMensaje)
    {
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DateTime fecha = DateTime.Now;
        DAOMensaje mensaje = new()
        {
            IDLineaConversacion = idLineaConversacion,
            IDTipoMensaje = "texto",
            IDDireccionMensaje = "salida",
            TelefonoOrigen = "6011234567",
            TelefonoDestino = "3001234567",
            Contenido = "respuesta",
            IdentificadorExternoMensaje = identificadorExternoMensaje,
            FechaMensaje = fecha,
            FechaCreacion = fecha,
            FechaActualizacion = fecha
        };

        contexto.Mensajes.Add(mensaje);
        await contexto.SaveChangesAsync();

        return mensaje.ID;
    }

    private static async Task<(DAOMensaje Mensaje, List<DAOOpcionMensaje> Opciones)> CrearMensajeSalienteInteractivoAsync(
        BaseDatosPrueba baseDatos,
        long idLineaConversacion,
        string identificadorExternoMensaje,
        params (string Identificador, string Titulo)[] opciones)
    {
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DateTime fecha = DateTime.Now;
        DAOMensaje mensaje = new()
        {
            IDLineaConversacion = idLineaConversacion,
            IDTipoMensaje = "botones",
            IDDireccionMensaje = "salida",
            TelefonoOrigen = "6011234567",
            TelefonoDestino = "3001234567",
            Contenido = "¿Confirmas la cita?",
            IdentificadorExternoMensaje = identificadorExternoMensaje,
            FechaMensaje = fecha,
            FechaCreacion = fecha,
            FechaActualizacion = fecha
        };

        contexto.Mensajes.Add(mensaje);
        await contexto.SaveChangesAsync();

        int orden = 0;
        List<DAOOpcionMensaje> opcionesMensaje = opciones
            .Select(opcion => new DAOOpcionMensaje
            {
                IDMensaje = mensaje.ID,
                Orden = ++orden,
                Identificador = opcion.Identificador,
                Titulo = opcion.Titulo
            })
            .ToList();

        contexto.OpcionesMensaje.AddRange(opcionesMensaje);
        await contexto.SaveChangesAsync();

        return (mensaje, opcionesMensaje);
    }

    private static IRegistrarMensajeEntranteAplicacion CrearAplicacion(
        BaseDatosPrueba baseDatos,
        TimeSpan? tiempoMaximoInactividad = null,
        IRegistroNotificacionAdministrador? registroNotificacionAdministrador = null,
        ConfiguracionTiposMensajeEntrada? configuracionTiposMensajeEntrada = null,
        IEnumerable<IObtencionArchivoCanal>? obtencionesArchivo = null)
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
            new ReglaProcesamientoMensajeEntrante(
                configuracionTiposMensajeEntrada ?? new ConfiguracionTiposMensajeEntrada()),
            obtencionesArchivo ?? [],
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

    private static DTORegistrarMensajeEntranteSolicitud CrearSolicitud(
        string cuenta,
        string identificadorExternoMensaje,
        string? identificadorExternoMensajeReferido = null)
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
                IdentificadorExternoMensajeReferido = identificadorExternoMensajeReferido,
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
