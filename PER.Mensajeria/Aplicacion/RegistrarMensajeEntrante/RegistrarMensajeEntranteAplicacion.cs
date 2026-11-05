namespace PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

public class RegistrarMensajeEntranteAplicacion : IRegistrarMensajeEntranteAplicacion
{
    private const string ClaveTipoProveedor = "tipo_proveedor";

    private readonly IUnitOfWork unitOfWork;
    private readonly ConfiguracionLineaConversacion configuracionLineaConversacion;
    private readonly IRegistroNotificacionAdministrador registroNotificacionAdministrador;
    private readonly IReglaProcesamientoMensajeEntrante reglaProcesamientoMensajeEntrante;
    private readonly ILogger<RegistrarMensajeEntranteAplicacion> logger;

    public RegistrarMensajeEntranteAplicacion(
        IUnitOfWork unitOfWork,
        ConfiguracionLineaConversacion configuracionLineaConversacion,
        IRegistroNotificacionAdministrador registroNotificacionAdministrador,
        IReglaProcesamientoMensajeEntrante reglaProcesamientoMensajeEntrante,
        ILogger<RegistrarMensajeEntranteAplicacion> logger)
    {
        this.unitOfWork = unitOfWork;
        this.configuracionLineaConversacion = configuracionLineaConversacion;
        this.registroNotificacionAdministrador = registroNotificacionAdministrador;
        this.reglaProcesamientoMensajeEntrante = reglaProcesamientoMensajeEntrante;
        this.logger = logger;
    }

    public async Task<DTORegistrarMensajeEntranteRespuesta> EjecutarAsync(DTORegistrarMensajeEntranteSolicitud solicitud, CancellationToken cancellationToken)
    {
        DTOMensajeEntrante mensajeSolicitud = solicitud.Mensaje;
        DAOCuentaCanal cuentaCanal = await ObtenerCuentaCanalAsync(mensajeSolicitud, cancellationToken);
        DTORegistrarMensajeEntranteRespuesta? respuestaExistente = await EvitarDuplicadosMensajesEntrantesAsync(
            cuentaCanal.ID,
            mensajeSolicitud.IdentificadorExternoMensaje,
            cancellationToken);

        if (respuestaExistente is not null)
            return respuestaExistente;

        bool transaccionIniciada = false;

        try
        {
            await unitOfWork.BeginTransactionAsync(cancellationToken);
            transaccionIniciada = true;

            DateTime fecha = DateTime.Now;
            DAOParticipanteConversacion participante = await ObtenerOCrearParticipanteAsync(mensajeSolicitud, cancellationToken);
            DAOConversacion conversacion = await ObtenerOCrearConversacionAsync(cuentaCanal.ID, participante.ID, fecha, cancellationToken);
            DAOLineaConversacion linea = await ObtenerOCrearLineaAsync(conversacion.ID, fecha, cancellationToken);
            long? idMensajeReferido = await ResolverMensajeReferidoAsync(
                conversacion.ID,
                mensajeSolicitud.IdentificadorExternoMensajeReferido,
                cancellationToken);
            List<DAOArchivoMensaje> archivos = [];

            DAOMensaje mensaje = new()
            {
                IDLineaConversacion = linea.ID,
                IDTipoMensaje = mensajeSolicitud.TipoMensaje,
                IDDireccionMensaje = "entrada",
                TelefonoOrigen = mensajeSolicitud.TelefonoOrigen,
                TelefonoDestino = mensajeSolicitud.TelefonoDestino,
                Contenido = mensajeSolicitud.Contenido,
                IdentificadorExternoMensaje = mensajeSolicitud.IdentificadorExternoMensaje,
                IDMensajeReferido = idMensajeReferido,
                IdentificadorExternoMensajeReferido = mensajeSolicitud.IdentificadorExternoMensajeReferido,
                FechaMensaje = ObtenerFechaMensaje(mensajeSolicitud.FechaMensaje, fecha),
                FechaCreacion = fecha,
                FechaActualizacion = fecha
            };

            await unitOfWork.MensajeRepositorio.AgregarAsync(mensaje, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            AccionProcesamientoMensajeEntrante accion =
                reglaProcesamientoMensajeEntrante.ObtenerAccion(mensajeSolicitud.TipoMensaje);
            await GuardarDatosNuevosAsync(mensajeSolicitud, mensaje.ID, cancellationToken);

            foreach (DTOArchivoMensaje archivoSolicitud in mensajeSolicitud.Archivos)
            {
                DAOArchivoMensaje archivo = new()
                {
                    IDMensaje = mensaje.ID,
                    IDTipoContenidoArchivo = archivoSolicitud.TipoContenido,
                    NombreArchivo = archivoSolicitud.NombreArchivo,
                    TamanoBytes = archivoSolicitud.TamanoBytes,
                    UbicacionArchivo = archivoSolicitud.UbicacionArchivo,
                    ProveedorAlmacenamiento = archivoSolicitud.ProveedorAlmacenamiento,
                    IdentificadorExternoArchivo = archivoSolicitud.IdentificadorExternoArchivo,
                    FechaCreacion = fecha
                };

                archivos.Add(archivo);
                await unitOfWork.ArchivoMensajeRepositorio.AgregarAsync(archivo, cancellationToken);
            }

            linea.FechaUltimaActividad = fecha;
            conversacion.FechaActualizacion = fecha;

            DAOProcesamientoInternoMensaje? procesamiento = null;
            long? idNotificacionAdministrador = null;

            switch (accion)
            {
                case AccionProcesamientoMensajeEntrante.NotificarAdministrador:
                    idNotificacionAdministrador = await RegistrarNotificacionNoSoportadoAsync(
                        mensajeSolicitud,
                        mensaje,
                        conversacion,
                        linea,
                        cancellationToken);
                    break;

                case AccionProcesamientoMensajeEntrante.Orquestar:
                    procesamiento = new DAOProcesamientoInternoMensaje
                    {
                        IDMensaje = mensaje.ID,
                        IDTipoProcesamientoInternoMensaje = "orquestar_entrada",
                        IDEstadoProcesamientoInternoMensaje = "pendiente",
                        Intentos = 0,
                        FechaCreacion = fecha
                    };

                    await unitOfWork.ProcesamientoInternoMensajeRepositorio.AgregarAsync(
                        procesamiento,
                        cancellationToken);
                    break;

                case AccionProcesamientoMensajeEntrante.Ninguna:
                default:
                    break;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            transaccionIniciada = false;

            long idMensaje = mensaje.ID;
            long idConversacion = conversacion.ID;
            long idLineaConversacion = linea.ID;

            foreach (DAOArchivoMensaje archivo in archivos)
            {
                unitOfWork.ArchivoMensajeRepositorio.LiberarRastreo(archivo);
            }

            unitOfWork.MensajeRepositorio.LiberarRastreo(mensaje);

            if (procesamiento is not null)
                unitOfWork.ProcesamientoInternoMensajeRepositorio.LiberarRastreo(procesamiento);

            unitOfWork.LineaConversacionRepositorio.LiberarRastreo(linea);
            unitOfWork.ConversacionRepositorio.LiberarRastreo(conversacion);

            return new DTORegistrarMensajeEntranteRespuesta
            {
                IDMensaje = idMensaje,
                IDConversacion = idConversacion,
                IDLineaConversacion = idLineaConversacion,
                IDProcesamientoInternoMensaje = procesamiento?.ID,
                IDNotificacionAdministrador = idNotificacionAdministrador,
                Registrado = true
            };
        }
        catch
        {
            if (transaccionIniciada)
                await unitOfWork.RollbackTransactionAsync(cancellationToken);

            throw;
        }
    }

    private async Task GuardarDatosNuevosAsync(
        DTOMensajeEntrante mensajeSolicitud,
        long idMensaje,
        CancellationToken cancellationToken)
    {
        foreach (DTOContactoMensaje contactoDto in mensajeSolicitud.Contactos.OrderBy(contacto => contacto.Orden))
        {
            DAOContacto contacto = new()
            {
                IDMensaje = idMensaje,
                Orden = contactoDto.Orden,
                NombreFormateado = contactoDto.NombreFormateado,
                Nombres = contactoDto.Nombres,
                Apellidos = contactoDto.Apellidos,
                Organizacion = contactoDto.Organizacion,
                Departamento = contactoDto.Departamento,
                Cargo = contactoDto.Cargo,
                FechaNacimiento = contactoDto.FechaNacimiento,
                Datos = contactoDto.Datos
                    .OrderBy(dato => dato.Orden)
                    .Select(dato => new DAODatoContacto
                    {
                        IDTipoDatoContacto = dato.Tipo,
                        Orden = dato.Orden,
                        Etiqueta = dato.Etiqueta,
                        Valor = dato.Valor,
                        IdentificadorWhatsapp = dato.IdentificadorWhatsApp
                    })
                    .ToList(),
                Direcciones = contactoDto.Direcciones
                    .OrderBy(direccion => direccion.Orden)
                    .Select(direccion => new DAODireccionContacto
                    {
                        Orden = direccion.Orden,
                        Etiqueta = direccion.Etiqueta,
                        Calle = direccion.Calle,
                        Ciudad = direccion.Ciudad,
                        DepartamentoEstado = direccion.DepartamentoEstado,
                        CodigoPostal = direccion.CodigoPostal,
                        Pais = direccion.Pais,
                        CodigoPais = direccion.CodigoPais
                    })
                    .ToList()
            };

            await unitOfWork.ContactoRepositorio.AgregarAsync(contacto, cancellationToken);
        }

        if (mensajeSolicitud.RespuestaInteractiva is DTORespuestaInteractivaMensaje respuestaInteractiva)
        {
            await unitOfWork.RespuestaInteractivaMensajeRepositorio.AgregarAsync(
                new DAORespuestaInteractivaMensaje
                {
                    IDMensaje = idMensaje,
                    IdentificadorOpcion = respuestaInteractiva.IdentificadorOpcion,
                    TituloOpcion = respuestaInteractiva.TituloOpcion,
                    DescripcionOpcion = respuestaInteractiva.DescripcionOpcion
                },
                cancellationToken);
        }

        foreach (DTOCampoFormularioMensaje campoDto in mensajeSolicitud.CamposFormulario.OrderBy(campo => campo.Orden))
        {
            await unitOfWork.CampoFormularioMensajeRepositorio.AgregarAsync(
                new DAOCampoFormularioMensaje
                {
                    IDMensaje = idMensaje,
                    Orden = campoDto.Orden,
                    Ruta = campoDto.Ruta,
                    Valor = campoDto.Valor
                },
                cancellationToken);
        }

        if (mensajeSolicitud.Pedido is DTOPedidoMensaje pedidoDto)
        {
            DAOPedidoMensaje pedido = new()
            {
                IDMensaje = idMensaje,
                IdentificadorCatalogo = pedidoDto.IdentificadorCatalogo,
                Productos = pedidoDto.Productos
                    .OrderBy(producto => producto.Orden)
                    .Select(producto => new DAOProductoPedidoMensaje
                    {
                        Orden = producto.Orden,
                        IdentificadorProducto = producto.IdentificadorProducto,
                        Cantidad = producto.Cantidad,
                        PrecioUnitario = producto.PrecioUnitario,
                        Moneda = producto.Moneda
                    })
                    .ToList()
            };

            await unitOfWork.PedidoMensajeRepositorio.AgregarAsync(pedido, cancellationToken);
        }

        if (mensajeSolicitud.ConfirmacionPago is DTOConfirmacionPagoMensaje confirmacionPago)
        {
            await unitOfWork.ConfirmacionPagoMensajeRepositorio.AgregarAsync(
                new DAOConfirmacionPagoMensaje
                {
                    IDMensaje = idMensaje,
                    Referencia = confirmacionPago.Referencia,
                    IdentificadorPago = confirmacionPago.IdentificadorPago,
                    Estado = confirmacionPago.Estado,
                    Importe = confirmacionPago.Importe,
                    Moneda = confirmacionPago.Moneda,
                    IdentificadorTransaccion = confirmacionPago.IdentificadorTransaccion,
                    TipoTransaccion = confirmacionPago.TipoTransaccion
                },
                cancellationToken);
        }

        if (mensajeSolicitud.PermisoLlamada is DTOPermisoLlamadaMensaje permisoLlamada)
        {
            await unitOfWork.PermisoLlamadaMensajeRepositorio.AgregarAsync(
                new DAOPermisoLlamadaMensaje
                {
                    IDMensaje = idMensaje,
                    Respuesta = permisoLlamada.Respuesta,
                    FechaExpiracion = permisoLlamada.FechaExpiracion
                },
                cancellationToken);
        }

        if (mensajeSolicitud.Autenticacion is DTOAutenticacionMensaje autenticacion)
        {
            await unitOfWork.AutenticacionMensajeRepositorio.AgregarAsync(
                new DAOAutenticacionMensaje
                {
                    IDMensaje = idMensaje,
                    Estado = autenticacion.Estado,
                    HashPasskey = autenticacion.HashPasskey
                },
                cancellationToken);
        }
    }

    private async Task<long> RegistrarNotificacionNoSoportadoAsync(
        DTOMensajeEntrante mensajeSolicitud,
        DAOMensaje mensaje,
        DAOConversacion conversacion,
        DAOLineaConversacion linea,
        CancellationToken cancellationToken)
    {
        string remitente = ObtenerRemitente(mensajeSolicitud);
        string? tipoProveedor = mensajeSolicitud.DatosProveedor
            .FirstOrDefault(dato => string.Equals(dato.Clave, ClaveTipoProveedor, StringComparison.OrdinalIgnoreCase))
            ?.Valor;
        string resumen = string.IsNullOrWhiteSpace(tipoProveedor)
            ? $"Mensaje no soportado de {remitente} en la conversación {conversacion.ID}"
            : $"Mensaje no soportado ({tipoProveedor}) de {remitente} en la conversación {conversacion.ID}";

        List<DatoNotificacionAdministrador> datos = [];
        HashSet<string> claves = new(StringComparer.OrdinalIgnoreCase);

        AgregarDato("id_mensaje", mensaje.ID.ToString(CultureInfo.InvariantCulture));
        AgregarDato("id_conversacion", conversacion.ID.ToString(CultureInfo.InvariantCulture));
        AgregarDato("id_linea_conversacion", linea.ID.ToString(CultureInfo.InvariantCulture));
        AgregarDato("remitente", remitente);
        AgregarDato("fecha_recepcion", mensaje.FechaMensaje.ToString("O", CultureInfo.InvariantCulture));

        if (!string.IsNullOrWhiteSpace(mensajeSolicitud.IdentificadorExternoMensaje))
            AgregarDato("identificador_externo_mensaje", mensajeSolicitud.IdentificadorExternoMensaje);

        AgregarDato("aviso", mensaje.Contenido ?? string.Empty);

        foreach (DTODatoProveedor datoProveedor in mensajeSolicitud.DatosProveedor)
        {
            AgregarDato(datoProveedor.Clave, datoProveedor.Valor);
        }

        return await registroNotificacionAdministrador.RegistrarAsync(
            new SolicitudRegistroNotificacionAdministrador
            {
                Tipo = TipoNotificacionAdministradorConstante.MensajeNoSoportado,
                Resumen = resumen,
                IDConversacion = conversacion.ID,
                IDMensaje = mensaje.ID,
                Datos = datos
            },
            cancellationToken);

        void AgregarDato(string clave, string valor)
        {
            if (!claves.Add(clave))
            {
                logger.LogWarning(
                    "Se omite el dato '{Clave}' de la notificacion del mensaje {IDMensaje} porque ya existe una clave con ese nombre.",
                    clave,
                    mensaje.ID);
                return;
            }

            datos.Add(new DatoNotificacionAdministrador(clave, valor ?? string.Empty));
        }
    }

    private static string ObtenerRemitente(DTOMensajeEntrante mensajeSolicitud)
    {
        if (!string.IsNullOrWhiteSpace(mensajeSolicitud.TelefonoOrigen))
            return mensajeSolicitud.TelefonoOrigen;

        return mensajeSolicitud.IdentificadorParticipante;
    }

    private async Task<DAOCuentaCanal> ObtenerCuentaCanalAsync(
        DTOMensajeEntrante mensajeSolicitud,
        CancellationToken cancellationToken)
    {
        DAOCuentaCanal? cuentaCanal = await (
            from cuenta in unitOfWork.CuentaCanalRepositorio.GetNoTracking()
            join canal in unitOfWork.CanalComunicacionRepositorio.GetNoTracking() on cuenta.IDCanalComunicacion equals canal.ID
            where canal.Canal == mensajeSolicitud.Canal
                && cuenta.Cuenta == mensajeSolicitud.Cuenta
                && cuenta.Activa
            select cuenta)
            .SingleOrDefaultAsync(cancellationToken);

        if (cuentaCanal is null)
        {
            throw new InvalidOperationException("No existe una cuenta activa para el canal indicado.");
        }

        return cuentaCanal;
    }

    private async Task<DTORegistrarMensajeEntranteRespuesta?> EvitarDuplicadosMensajesEntrantesAsync(
        long idCuentaCanal,
        string? identificadorExternoMensaje,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(identificadorExternoMensaje))
        {
            return null;
        }

        var mensajeExistente = await (
            from mensaje in unitOfWork.MensajeRepositorio.GetNoTracking()
            join linea in unitOfWork.LineaConversacionRepositorio.GetNoTracking() on mensaje.IDLineaConversacion equals linea.ID
            join conversacion in unitOfWork.ConversacionRepositorio.GetNoTracking() on linea.IDConversacion equals conversacion.ID
            where conversacion.IDCuentaCanal == idCuentaCanal
                && mensaje.IDDireccionMensaje == "entrada"
                && mensaje.IdentificadorExternoMensaje == identificadorExternoMensaje
            select new
            {
                Mensaje = mensaje,
                Linea = linea,
                Conversacion = conversacion
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (mensajeExistente is null)
        {
            return null;
        }

        long? idProcesamientoInternoMensaje = await unitOfWork.ProcesamientoInternoMensajeRepositorio.GetNoTracking()
            .Where(procesamientoActual => procesamientoActual.IDMensaje == mensajeExistente.Mensaje.ID
                && procesamientoActual.IDTipoProcesamientoInternoMensaje == "orquestar_entrada")
            .Select(procesamientoActual => (long?)procesamientoActual.ID)
            .SingleOrDefaultAsync(cancellationToken);

        return new DTORegistrarMensajeEntranteRespuesta
        {
            IDMensaje = mensajeExistente.Mensaje.ID,
            IDConversacion = mensajeExistente.Conversacion.ID,
            IDLineaConversacion = mensajeExistente.Linea.ID,
            IDProcesamientoInternoMensaje = idProcesamientoInternoMensaje,
            Registrado = false
        };
    }

    private async Task<long?> ResolverMensajeReferidoAsync(
        long idConversacion,
        string? identificadorExternoMensajeReferido,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(identificadorExternoMensajeReferido))
        {
            return null;
        }

        return await (
            from mensaje in unitOfWork.MensajeRepositorio.GetNoTracking()
            join linea in unitOfWork.LineaConversacionRepositorio.GetNoTracking()
                on mensaje.IDLineaConversacion equals linea.ID
            where linea.IDConversacion == idConversacion
                && mensaje.IdentificadorExternoMensaje == identificadorExternoMensajeReferido
            orderby mensaje.ID descending
            select (long?)mensaje.ID)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<DAOParticipanteConversacion> ObtenerOCrearParticipanteAsync(
        DTOMensajeEntrante mensajeSolicitud,
        CancellationToken cancellationToken)
    {
        DAOParticipanteConversacion? participante = await unitOfWork.ParticipanteConversacionRepositorio.GetNoTracking()
            .SingleOrDefaultAsync(
                participanteActual => participanteActual.IDTipoParticipanteConversacion == mensajeSolicitud.TipoParticipante
                    && participanteActual.IdentificadorParticipante == mensajeSolicitud.IdentificadorParticipante,
                cancellationToken);

        if (participante is not null)
        {
            return participante;
        }

        participante = new DAOParticipanteConversacion
        {
            IDTipoParticipanteConversacion = mensajeSolicitud.TipoParticipante,
            IdentificadorParticipante = mensajeSolicitud.IdentificadorParticipante
        };

        await unitOfWork.ParticipanteConversacionRepositorio.AgregarAsync(participante, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        unitOfWork.ParticipanteConversacionRepositorio.LiberarRastreo(participante);

        return participante;
    }

    private async Task<DAOConversacion> ObtenerOCrearConversacionAsync(
        long idCuentaCanal,
        long idParticipanteConversacion,
        DateTime fecha,
        CancellationToken cancellationToken)
    {
        DAOConversacion? conversacion = await (
            from conversacionActual in unitOfWork.ConversacionRepositorio.Get()
            join conversacionParticipante in unitOfWork.ConversacionParticipanteRepositorio.Get()
                on conversacionActual.ID equals conversacionParticipante.IDConversacion
            where conversacionActual.IDCuentaCanal == idCuentaCanal
                && conversacionParticipante.IDParticipanteConversacion == idParticipanteConversacion
                && conversacionParticipante.Activo
            orderby conversacionActual.FechaActualizacion descending
            select conversacionActual)
            .FirstOrDefaultAsync(cancellationToken);

        if (conversacion is not null)
            return conversacion;

        conversacion = new DAOConversacion
        {
            IDCuentaCanal = idCuentaCanal,
            FechaCreacion = fecha,
            FechaActualizacion = fecha
        };

        await unitOfWork.ConversacionRepositorio.AgregarAsync(conversacion, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        DAOConversacionParticipante nuevaConversacionParticipante = new()
        {
            IDConversacion = conversacion.ID,
            IDParticipanteConversacion = idParticipanteConversacion,
            FechaUnion = fecha,
            Activo = true
        };

        await unitOfWork.ConversacionParticipanteRepositorio.AgregarAsync(nuevaConversacionParticipante, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        unitOfWork.ConversacionParticipanteRepositorio.LiberarRastreo(nuevaConversacionParticipante);

        return conversacion;
    }

    private async Task<DAOLineaConversacion> ObtenerOCrearLineaAsync(
        long idConversacion,
        DateTime fecha,
        CancellationToken cancellationToken)
    {
        DAOLineaConversacion? linea = await unitOfWork.LineaConversacionRepositorio.Get()
            .Where(lineaActual => lineaActual.IDConversacion == idConversacion && lineaActual.Activa)
            .OrderByDescending(lineaActual => lineaActual.FechaUltimaActividad)
            .FirstOrDefaultAsync(cancellationToken);

        if (linea is not null && fecha - linea.FechaUltimaActividad <= configuracionLineaConversacion.TiempoMaximoInactividad)
            return linea;

        if (linea is not null)
        {
            linea.Activa = false;
            unitOfWork.LineaConversacionRepositorio.Actualizar(linea);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            unitOfWork.LineaConversacionRepositorio.LiberarRastreo(linea);
        }

        linea = new DAOLineaConversacion
        {
            IDConversacion = idConversacion,
            FechaInicio = fecha,
            FechaUltimaActividad = fecha,
            Activa = true
        };

        await unitOfWork.LineaConversacionRepositorio.AgregarAsync(linea, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return linea;
    }

    private static DateTime ObtenerFechaMensaje(DateTime fechaMensaje, DateTime fechaReferencia)
    {
        if (fechaMensaje == default)
        {
            return fechaReferencia;
        }

        return fechaMensaje;
    }
}
