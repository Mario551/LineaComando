namespace PER.Mensajeria.Aplicacion.OrquestarMensajeContexto;

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.ColaMensajeria.Salida;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

public class OrquestarMensajeContextoAplicacion : IOrquestarMensajeContextoAplicacion
{
    private const string EstadoPendiente = "pendiente";
    private const string EstadoEnProceso = "en_proceso";
    private const string EstadoProcesado = "procesado";
    private const string EstadoError = "error";

    private readonly IUnitOfWorkFactory unitOfWorkFactory;
    private readonly IContextoConversacionServicio contextoConversacionServicio;
    private readonly IPrepararArchivosMensajeAplicacion prepararArchivosMensajeAplicacion;
    private readonly IRegistrarMensajeSalidaAplicacion registrarMensajeSalidaAplicacion;
    private readonly IColaEventosMensajeriaSalidaServicio colaEventosMensajeriaSalidaServicio;
    private readonly ILogger<OrquestarMensajeContextoAplicacion> logger;

    public OrquestarMensajeContextoAplicacion(
        IUnitOfWorkFactory unitOfWorkFactory,
        IContextoConversacionServicio contextoConversacionServicio,
        IPrepararArchivosMensajeAplicacion prepararArchivosMensajeAplicacion,
        IRegistrarMensajeSalidaAplicacion registrarMensajeSalidaAplicacion,
        IColaEventosMensajeriaSalidaServicio colaEventosMensajeriaSalidaServicio,
        ILogger<OrquestarMensajeContextoAplicacion> logger)
    {
        this.unitOfWorkFactory = unitOfWorkFactory;
        this.contextoConversacionServicio = contextoConversacionServicio;
        this.prepararArchivosMensajeAplicacion = prepararArchivosMensajeAplicacion;
        this.registrarMensajeSalidaAplicacion = registrarMensajeSalidaAplicacion;
        this.colaEventosMensajeriaSalidaServicio = colaEventosMensajeriaSalidaServicio;
        this.logger = logger;
    }

    public async Task<ResultadoOrquestarMensajeContexto> EjecutarAsync(
        long idProcesamientoInternoMensaje,
        CancellationToken cancellationToken)
    {
        return await EjecutarAsync(
            new[] { idProcesamientoInternoMensaje },
            cancellationToken);
    }

    public async Task<ResultadoOrquestarMensajeContexto> EjecutarAsync(
        IReadOnlyList<long> idsProcesamientosInternosMensaje,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<long> idsProcesamientos = ValidarIDsProcesamientos(
            idsProcesamientosInternosMensaje);
        DatosProcesamientoMensaje? datosProcesamiento = await PrepararProcesamientosAsync(
            idsProcesamientos,
            cancellationToken);

        if (datosProcesamiento is null)
        {
            logger.LogDebug(
                "Lote ignorado porque todos sus procesamientos ya estan en estado terminal. IDsProcesamientosInternosMensaje={IDsProcesamientosInternosMensaje}",
                string.Join(",", idsProcesamientos));
            return ResultadoOrquestarMensajeContexto.Procesado();
        }

        try
        {
            await prepararArchivosMensajeAplicacion.EjecutarAsync(
                datosProcesamiento.SolicitudContexto.MensajesEntrantes,
                cancellationToken);

            ResultadoContextoConversacion resultadoContexto = await contextoConversacionServicio.ResolverAsync(
                datosProcesamiento.SolicitudContexto,
                cancellationToken);

            if (resultadoContexto.TipoResultado == ResultadoContextoConversacionTipo.Error)
            {
                throw new InvalidOperationException(resultadoContexto.Error ?? "El contexto devolvio error.");
            }

            if (resultadoContexto.TipoResultado == ResultadoContextoConversacionTipo.LimiteIteracionesAlcanzado)
            {
                throw new LimiteIteracionesContextoException(
                    resultadoContexto.Error ?? "Se alcanzo el maximo de iteraciones del contexto.",
                    resultadoContexto);
            }

            if (resultadoContexto.TipoResultado == ResultadoContextoConversacionTipo.LimiteVentanaAlcanzado)
            {
                ResultadoCompactacionIntencionContexto compactacion = resultadoContexto.Compactacion
                    ?? throw new InvalidOperationException("El limite de ventana debe incluir una compactacion valida.");

                return ResultadoOrquestarMensajeContexto.RenovarLinea(
                    compactacion,
                    datosProcesamiento.IDMensaje,
                    datosProcesamiento.IDsMensajes,
                    datosProcesamiento.IDsProcesamientosInternosMensaje,
                    datosProcesamiento.IDConversacion,
                    datosProcesamiento.IDLineaConversacion);
            }

            foreach (MensajeSalienteContexto mensajeSaliente in resultadoContexto.MensajesSalientes)
            {
                SolicitudRegistrarMensajeSalida solicitudRegistrarSalida = CrearSolicitudRegistrarSalida(
                    mensajeSaliente,
                    datosProcesamiento.IDConversacion,
                    datosProcesamiento.IDLineaConversacion);

                ResultadoRegistrarMensajeSalida resultadoRegistro = await registrarMensajeSalidaAplicacion.EjecutarAsync(
                    solicitudRegistrarSalida,
                    cancellationToken);

                colaEventosMensajeriaSalidaServicio.Publicar(new EventoMensajeriaSalida
                {
                    IDEnvioMensaje = resultadoRegistro.IDEnvioMensaje,
                    FechaCreacion = DateTime.Now
                });
            }

            await MarcarProcesadosAsync(
                datosProcesamiento.IDsProcesamientosInternosMensaje,
                cancellationToken);

            return resultadoContexto.TipoResultado == ResultadoContextoConversacionTipo.SinSalidas
                ? ResultadoOrquestarMensajeContexto.SinSalidas()
                : ResultadoOrquestarMensajeContexto.Procesado();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation(
                "Lote cancelado por apagado. Sus procesamientos se conservan en proceso para rehidratacion. IDsProcesamientosInternosMensaje={IDsProcesamientosInternosMensaje}",
                string.Join(",", datosProcesamiento.IDsProcesamientosInternosMensaje));
            throw;
        }
        catch (Exception excepcion)
        {
            logger.LogError(
                excepcion,
                "Error orquestando lote de mensajes de entrada. IDsProcesamientosInternosMensaje={IDsProcesamientosInternosMensaje}, IDsMensajes={IDsMensajes}, IDConversacion={IDConversacion}, IDLineaConversacion={IDLineaConversacion}",
                string.Join(",", datosProcesamiento.IDsProcesamientosInternosMensaje),
                string.Join(",", datosProcesamiento.IDsMensajes),
                datosProcesamiento.IDConversacion,
                datosProcesamiento.IDLineaConversacion);

            await MarcarErroresAsync(
                datosProcesamiento.IDsProcesamientosInternosMensaje,
                excepcion.Message,
                cancellationToken,
                excepcion is LimiteIteracionesContextoException limiteIteraciones
                    ? datosProcesamiento
                    : null,
                excepcion is LimiteIteracionesContextoException limiteResultado
                    ? limiteResultado.Resultado
                    : null);
            return ResultadoOrquestarMensajeContexto.ConError(excepcion.Message);
        }
    }

    public Task MarcarErroresLoteAsync(
        IReadOnlyList<long> idsProcesamientosInternosMensaje,
        string error,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<long> idsValidos = ValidarIDsProcesamientos(idsProcesamientosInternosMensaje);
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return MarcarErroresAsync(idsValidos, error, cancellationToken);
    }

    private static SolicitudRegistrarMensajeSalida CrearSolicitudRegistrarSalida(
        MensajeSalienteContexto mensajeSaliente,
        long idConversacion,
        long idLineaConversacion)
    {
        return new SolicitudRegistrarMensajeSalida
        {
            IDConversacion = idConversacion,
            IDLineaConversacion = idLineaConversacion,
            TipoMensaje = mensajeSaliente.TipoMensaje,
            TelefonoOrigen = mensajeSaliente.TelefonoOrigen,
            TelefonoDestino = mensajeSaliente.TelefonoDestino,
            Contenido = mensajeSaliente.Contenido,
            FechaMensaje = mensajeSaliente.FechaMensaje,
            Archivos = mensajeSaliente.Archivos
                .Select(archivo => new ArchivoRegistrarMensajeSalida
                {
                    NombreArchivo = archivo.NombreArchivo,
                    TipoContenido = archivo.TipoContenido,
                    TamanoBytes = archivo.TamanoBytes,
                    UbicacionArchivo = archivo.UbicacionArchivo,
                    ProveedorAlmacenamiento = archivo.ProveedorAlmacenamiento,
                    IdentificadorExternoArchivo = archivo.IdentificadorExternoArchivo
                })
                .ToList(),
            Interactivo = mensajeSaliente.Interactivo is MensajeInteractivoSalienteContexto interactivo
                ? new InteractivoRegistrarMensajeSalida
                {
                    Encabezado = interactivo.Encabezado,
                    Pie = interactivo.Pie,
                    TextoBoton = interactivo.TextoBoton
                }
                : null,
            Opciones = mensajeSaliente.Opciones
                .Select(opcion => new OpcionRegistrarMensajeSalida
                {
                    Orden = opcion.Orden,
                    Seccion = opcion.Seccion,
                    Identificador = opcion.Identificador,
                    Titulo = opcion.Titulo,
                    Descripcion = opcion.Descripcion
                })
                .ToList(),
            Contactos = mensajeSaliente.Contactos
        };
    }

    private async Task<DatosProcesamientoMensaje?> PrepararProcesamientosAsync(
        IReadOnlyList<long> idsProcesamientosInternosMensaje,
        CancellationToken cancellationToken)
    {
        await using IUnitOfWorkScope alcanceUnitOfWork = unitOfWorkFactory.Crear();
        IUnitOfWork unitOfWork = alcanceUnitOfWork.UnitOfWork;

        List<DAOProcesamientoInternoMensaje> procesamientos = await unitOfWork.ProcesamientoInternoMensajeRepositorio.Get()
            .Where(procesamiento => idsProcesamientosInternosMensaje.Contains(procesamiento.ID))
            .ToListAsync(cancellationToken);
        if (procesamientos.Count != idsProcesamientosInternosMensaje.Count)
        {
            HashSet<long> idsEncontrados = procesamientos
                .Select(procesamiento => procesamiento.ID)
                .ToHashSet();
            string idsFaltantes = string.Join(
                ",",
                idsProcesamientosInternosMensaje.Where(id => !idsEncontrados.Contains(id)));
            throw new InvalidOperationException(
                $"No se encontraron los procesamientos internos del lote: {idsFaltantes}.");
        }

        List<DAOProcesamientoInternoMensaje> procesamientosActivos = procesamientos
            .Where(procesamiento =>
                procesamiento.IDEstadoProcesamientoInternoMensaje is not EstadoProcesado and not EstadoError)
            .ToList();
        if (procesamientosActivos.Count == 0)
        {
            return null;
        }

        DAOProcesamientoInternoMensaje? procesamientoEstadoInvalido = procesamientosActivos
            .FirstOrDefault(procesamiento =>
                procesamiento.IDEstadoProcesamientoInternoMensaje is not EstadoPendiente and not EstadoEnProceso);
        if (procesamientoEstadoInvalido is not null)
        {
            throw new InvalidOperationException(
                $"El procesamiento {procesamientoEstadoInvalido.ID} tiene el estado no soportado '{procesamientoEstadoInvalido.IDEstadoProcesamientoInternoMensaje}'.");
        }

        List<long> idsMensajes = procesamientosActivos
            .Select(procesamiento => procesamiento.IDMensaje)
            .Distinct()
            .ToList();
        List<DAOMensaje> mensajesEntrada = await unitOfWork.MensajeRepositorio.Get()
            .Where(mensaje => idsMensajes.Contains(mensaje.ID))
            .ToListAsync(cancellationToken);
        if (mensajesEntrada.Count != idsMensajes.Count)
        {
            throw new InvalidOperationException(
                "No se encontraron todos los mensajes asociados a los procesamientos del lote.");
        }

        List<long> idsLineas = mensajesEntrada
            .Select(mensaje => mensaje.IDLineaConversacion)
            .Distinct()
            .ToList();
        List<DAOLineaConversacion> lineasReferenciadas = await unitOfWork.LineaConversacionRepositorio.GetNoTracking()
            .Where(linea => idsLineas.Contains(linea.ID))
            .ToListAsync(cancellationToken);
        if (lineasReferenciadas.Count != idsLineas.Count)
        {
            throw new InvalidOperationException(
                "No se encontraron todas las lineas asociadas a los mensajes del lote.");
        }

        List<long> idsConversaciones = lineasReferenciadas
            .Select(linea => linea.IDConversacion)
            .Distinct()
            .ToList();
        if (idsConversaciones.Count != 1)
        {
            throw new InvalidOperationException(
                "Todos los mensajes de un lote deben pertenecer a la misma conversacion.");
        }

        long idConversacion = idsConversaciones[0];
        DAOLineaConversacion linea;
        if (lineasReferenciadas.Count == 1 && lineasReferenciadas[0].Activa)
        {
            linea = lineasReferenciadas[0];
        }
        else
        {
            linea = await unitOfWork.LineaConversacionRepositorio.GetNoTracking()
                .Where(lineaActual => lineaActual.IDConversacion == idConversacion && lineaActual.Activa)
                .OrderByDescending(lineaActual => lineaActual.FechaInicio)
                .ThenByDescending(lineaActual => lineaActual.ID)
                .FirstAsync(cancellationToken);

            foreach (DAOMensaje mensajeEntrada in mensajesEntrada)
            {
                mensajeEntrada.IDLineaConversacion = linea.ID;
            }
        }

        DAOConversacion conversacion = await unitOfWork.ConversacionRepositorio.GetNoTracking()
            .SingleAsync(conversacionActual => conversacionActual.ID == linea.IDConversacion, cancellationToken);

        List<ArchivoMensajeLote> archivos = await unitOfWork.ArchivoMensajeRepositorio.GetNoTracking()
            .Where(archivo => idsMensajes.Contains(archivo.IDMensaje))
            .Select(archivo => new ArchivoMensajeLote
            {
                IDMensaje = archivo.IDMensaje,
                Archivo = new ArchivoMensajeContexto
                {
                    IDArchivoMensaje = archivo.ID,
                    NombreArchivo = archivo.NombreArchivo,
                    TipoContenido = archivo.IDTipoContenidoArchivo,
                    TamanoBytes = archivo.TamanoBytes,
                    UbicacionArchivo = archivo.UbicacionArchivo,
                    ProveedorAlmacenamiento = archivo.ProveedorAlmacenamiento,
                    IdentificadorExternoArchivo = archivo.IdentificadorExternoArchivo,
                    EstadoPreparacion = archivo.IDEstadoPreparacionArchivo
                }
            })
            .ToListAsync(cancellationToken);

        List<DAOContacto> contactos = await unitOfWork.ContactoRepositorio.GetNoTracking()
            .Where(contacto => idsMensajes.Contains(contacto.IDMensaje))
            .ToListAsync(cancellationToken);
        List<long> idsContactos = contactos
            .Select(contacto => contacto.ID)
            .ToList();
        List<DAODatoContacto> datosContacto = await unitOfWork.DatoContactoRepositorio.GetNoTracking()
            .Where(dato => idsContactos.Contains(dato.IDContacto))
            .ToListAsync(cancellationToken);
        List<DAODireccionContacto> direccionesContacto = await unitOfWork.DireccionContactoRepositorio.GetNoTracking()
            .Where(direccion => idsContactos.Contains(direccion.IDContacto))
            .ToListAsync(cancellationToken);

        List<DAORespuestaInteractivaMensaje> respuestasInteractivas =
            await unitOfWork.RespuestaInteractivaMensajeRepositorio.GetNoTracking()
                .Where(respuesta => idsMensajes.Contains(respuesta.IDMensaje))
                .ToListAsync(cancellationToken);
        List<long> idsOpcionesRespuestas = respuestasInteractivas
            .Where(respuesta => respuesta.IDOpcionMensaje.HasValue)
            .Select(respuesta => respuesta.IDOpcionMensaje!.Value)
            .Distinct()
            .ToList();
        Dictionary<long, DAOOpcionMensaje> opcionesRespuestas = (
            await unitOfWork.OpcionMensajeRepositorio.GetNoTracking()
                .Where(opcion => idsOpcionesRespuestas.Contains(opcion.ID))
                .ToListAsync(cancellationToken))
            .ToDictionary(opcion => opcion.ID);
        List<DAOCampoFormularioMensaje> camposFormulario = await unitOfWork.CampoFormularioMensajeRepositorio.GetNoTracking()
            .Where(campo => idsMensajes.Contains(campo.IDMensaje))
            .ToListAsync(cancellationToken);

        List<DAOPedidoMensaje> pedidos = await unitOfWork.PedidoMensajeRepositorio.GetNoTracking()
            .Where(pedido => idsMensajes.Contains(pedido.IDMensaje))
            .ToListAsync(cancellationToken);
        List<long> idsPedidos = pedidos
            .Select(pedido => pedido.ID)
            .ToList();
        List<DAOProductoPedidoMensaje> productosPedido = await unitOfWork.ProductoPedidoMensajeRepositorio.GetNoTracking()
            .Where(producto => idsPedidos.Contains(producto.IDPedidoMensaje))
            .ToListAsync(cancellationToken);

        List<DAOConfirmacionPagoMensaje> confirmacionesPago =
            await unitOfWork.ConfirmacionPagoMensajeRepositorio.GetNoTracking()
                .Where(confirmacion => idsMensajes.Contains(confirmacion.IDMensaje))
                .ToListAsync(cancellationToken);
        List<DAOPermisoLlamadaMensaje> permisosLlamada =
            await unitOfWork.PermisoLlamadaMensajeRepositorio.GetNoTracking()
                .Where(permiso => idsMensajes.Contains(permiso.IDMensaje))
                .ToListAsync(cancellationToken);
        List<DAOAutenticacionMensaje> autenticaciones =
            await unitOfWork.AutenticacionMensajeRepositorio.GetNoTracking()
                .Where(autenticacion => idsMensajes.Contains(autenticacion.IDMensaje))
                .ToListAsync(cancellationToken);

        List<long> idsMensajesReferidos = mensajesEntrada
            .Where(mensaje => mensaje.IDMensajeReferido.HasValue)
            .Select(mensaje => mensaje.IDMensajeReferido!.Value)
            .Distinct()
            .ToList();
        Dictionary<long, MensajeReferidoContexto> mensajesReferidos = (
            await unitOfWork.MensajeRepositorio.GetNoTracking()
                .Where(mensaje => idsMensajesReferidos.Contains(mensaje.ID))
                .Select(mensaje => new MensajeReferidoContexto
                {
                    IDMensaje = mensaje.ID,
                    TipoMensaje = mensaje.IDTipoMensaje,
                    Contenido = mensaje.Contenido,
                    Direccion = mensaje.IDDireccionMensaje
                })
                .ToListAsync(cancellationToken))
            .ToDictionary(mensaje => mensaje.IDMensaje);

        foreach (DAOProcesamientoInternoMensaje procesamiento in procesamientosActivos)
        {
            procesamiento.IDEstadoProcesamientoInternoMensaje = EstadoEnProceso;
            procesamiento.Error = null;
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        Dictionary<long, DAOProcesamientoInternoMensaje> procesamientosPorMensaje = procesamientosActivos
            .ToDictionary(procesamiento => procesamiento.IDMensaje);
        List<MensajeEntranteContexto> mensajesContexto = mensajesEntrada
            .OrderBy(mensaje => mensaje.FechaMensaje)
            .ThenBy(mensaje => mensaje.ID)
            .Select(mensaje => new MensajeEntranteContexto
            {
                IDProcesamientoInternoMensaje = procesamientosPorMensaje[mensaje.ID].ID,
                IDMensaje = mensaje.ID,
                TipoMensaje = mensaje.IDTipoMensaje,
                TelefonoOrigen = mensaje.TelefonoOrigen,
                TelefonoDestino = mensaje.TelefonoDestino,
                Contenido = mensaje.Contenido,
                IdentificadorExternoMensaje = mensaje.IdentificadorExternoMensaje,
                IDMensajeReferido = mensaje.IDMensajeReferido,
                IdentificadorExternoMensajeReferido = mensaje.IdentificadorExternoMensajeReferido,
                MensajeReferido = mensaje.IDMensajeReferido.HasValue
                    ? mensajesReferidos.GetValueOrDefault(mensaje.IDMensajeReferido.Value)
                    : null,
                FechaMensaje = mensaje.FechaMensaje,
                Archivos = archivos
                    .Where(archivo => archivo.IDMensaje == mensaje.ID)
                    .Select(archivo => archivo.Archivo)
                    .ToList(),
                Contactos = contactos
                    .Where(contacto => contacto.IDMensaje == mensaje.ID)
                    .OrderBy(contacto => contacto.Orden)
                    .ThenBy(contacto => contacto.ID)
                    .Select(contacto => new DTOContactoMensaje
                    {
                        Orden = contacto.Orden,
                        NombreFormateado = contacto.NombreFormateado,
                        Nombres = contacto.Nombres,
                        Apellidos = contacto.Apellidos,
                        Organizacion = contacto.Organizacion,
                        Departamento = contacto.Departamento,
                        Cargo = contacto.Cargo,
                        FechaNacimiento = contacto.FechaNacimiento,
                        Datos = datosContacto
                            .Where(dato => dato.IDContacto == contacto.ID)
                            .OrderBy(dato => dato.Orden)
                            .ThenBy(dato => dato.ID)
                            .Select(dato => new DTODatoContactoMensaje
                            {
                                Tipo = dato.IDTipoDatoContacto,
                                Orden = dato.Orden,
                                Etiqueta = dato.Etiqueta,
                                Valor = dato.Valor,
                                IdentificadorWhatsApp = dato.IdentificadorWhatsapp
                            })
                            .ToList(),
                        Direcciones = direccionesContacto
                            .Where(direccion => direccion.IDContacto == contacto.ID)
                            .OrderBy(direccion => direccion.Orden)
                            .ThenBy(direccion => direccion.ID)
                            .Select(direccion => new DTODireccionContactoMensaje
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
                    })
                    .ToList(),
                RespuestaInteractiva = respuestasInteractivas
                    .Where(respuesta => respuesta.IDMensaje == mensaje.ID)
                    .Select(respuesta => new DTORespuestaInteractivaMensaje
                    {
                        IdentificadorOpcion = respuesta.IdentificadorOpcion,
                        TituloOpcion = respuesta.TituloOpcion,
                        DescripcionOpcion = respuesta.DescripcionOpcion
                            ?? ObtenerDescripcionOpcion(opcionesRespuestas, respuesta.IDOpcionMensaje)
                    })
                    .SingleOrDefault(),
                CamposFormulario = camposFormulario
                    .Where(campo => campo.IDMensaje == mensaje.ID)
                    .OrderBy(campo => campo.Orden)
                    .ThenBy(campo => campo.ID)
                    .Select(campo => new DTOCampoFormularioMensaje
                    {
                        Orden = campo.Orden,
                        Ruta = campo.Ruta,
                        Valor = campo.Valor
                    })
                    .ToList(),
                Pedido = pedidos
                    .Where(pedido => pedido.IDMensaje == mensaje.ID)
                    .Select(pedido => new DTOPedidoMensaje
                    {
                        IdentificadorCatalogo = pedido.IdentificadorCatalogo,
                        Productos = productosPedido
                            .Where(producto => producto.IDPedidoMensaje == pedido.ID)
                            .OrderBy(producto => producto.Orden)
                            .ThenBy(producto => producto.ID)
                            .Select(producto => new DTOProductoPedidoMensaje
                            {
                                Orden = producto.Orden,
                                IdentificadorProducto = producto.IdentificadorProducto,
                                Cantidad = producto.Cantidad,
                                PrecioUnitario = producto.PrecioUnitario,
                                Moneda = producto.Moneda
                            })
                            .ToList()
                    })
                    .SingleOrDefault(),
                ConfirmacionPago = confirmacionesPago
                    .Where(confirmacion => confirmacion.IDMensaje == mensaje.ID)
                    .Select(confirmacion => new DTOConfirmacionPagoMensaje
                    {
                        Referencia = confirmacion.Referencia,
                        IdentificadorPago = confirmacion.IdentificadorPago,
                        Estado = confirmacion.Estado,
                        Importe = confirmacion.Importe,
                        Moneda = confirmacion.Moneda,
                        IdentificadorTransaccion = confirmacion.IdentificadorTransaccion,
                        TipoTransaccion = confirmacion.TipoTransaccion
                    })
                    .SingleOrDefault(),
                PermisoLlamada = permisosLlamada
                    .Where(permiso => permiso.IDMensaje == mensaje.ID)
                    .Select(permiso => new DTOPermisoLlamadaMensaje
                    {
                        Respuesta = permiso.Respuesta,
                        FechaExpiracion = permiso.FechaExpiracion
                    })
                    .SingleOrDefault(),
                Autenticacion = autenticaciones
                    .Where(autenticacion => autenticacion.IDMensaje == mensaje.ID)
                    .Select(autenticacion => new DTOAutenticacionMensaje
                    {
                        Estado = autenticacion.Estado,
                        HashPasskey = autenticacion.HashPasskey
                    })
                    .SingleOrDefault()
            })
            .ToList();
        DAOProcesamientoInternoMensaje procesamientoCoordinador = procesamientosActivos
            .OrderBy(procesamiento => procesamiento.FechaCreacion)
            .ThenBy(procesamiento => procesamiento.ID)
            .First();
        MensajeEntranteContexto mensajeCoordinador = mensajesContexto
            .Single(mensaje => mensaje.IDMensaje == procesamientoCoordinador.IDMensaje);

        return new DatosProcesamientoMensaje
        {
            IDMensaje = mensajeCoordinador.IDMensaje,
            IDsMensajes = mensajesContexto.Select(mensaje => mensaje.IDMensaje).ToList(),
            UltimoMensaje = mensajesContexto[^1],
            IDsProcesamientosInternosMensaje = procesamientosActivos
                .OrderBy(procesamiento => procesamiento.FechaCreacion)
                .ThenBy(procesamiento => procesamiento.ID)
                .Select(procesamiento => procesamiento.ID)
                .ToList(),
            IDConversacion = conversacion.ID,
            IDLineaConversacion = linea.ID,
            SolicitudContexto = new SolicitudContextoConversacion
            {
                IDProcesamientoInternoMensaje = procesamientoCoordinador.ID,
                IDsProcesamientosInternosMensaje = procesamientosActivos
                    .OrderBy(procesamiento => procesamiento.FechaCreacion)
                    .ThenBy(procesamiento => procesamiento.ID)
                    .Select(procesamiento => procesamiento.ID)
                    .ToList(),
                IDMensaje = mensajeCoordinador.IDMensaje,
                IDConversacion = conversacion.ID,
                IDLineaConversacion = linea.ID,
                IDCuentaCanal = conversacion.IDCuentaCanal,
                TipoMensaje = mensajeCoordinador.TipoMensaje,
                TelefonoOrigen = mensajeCoordinador.TelefonoOrigen,
                TelefonoDestino = mensajeCoordinador.TelefonoDestino,
                Contenido = mensajeCoordinador.Contenido,
                IdentificadorExternoMensaje = mensajeCoordinador.IdentificadorExternoMensaje,
                IDMensajeReferido = mensajeCoordinador.IDMensajeReferido,
                IdentificadorExternoMensajeReferido = mensajeCoordinador.IdentificadorExternoMensajeReferido,
                MensajeReferido = mensajeCoordinador.MensajeReferido,
                FechaMensaje = mensajeCoordinador.FechaMensaje,
                Archivos = mensajeCoordinador.Archivos,
                Contactos = mensajeCoordinador.Contactos,
                RespuestaInteractiva = mensajeCoordinador.RespuestaInteractiva,
                CamposFormulario = mensajeCoordinador.CamposFormulario,
                Pedido = mensajeCoordinador.Pedido,
                ConfirmacionPago = mensajeCoordinador.ConfirmacionPago,
                PermisoLlamada = mensajeCoordinador.PermisoLlamada,
                Autenticacion = mensajeCoordinador.Autenticacion,
                MensajesEntrantes = mensajesContexto
            }
        };
    }

    private static string? ObtenerDescripcionOpcion(
        IReadOnlyDictionary<long, DAOOpcionMensaje> opciones,
        long? idOpcionMensaje)
    {
        if (!idOpcionMensaje.HasValue)
        {
            return null;
        }

        return opciones.TryGetValue(idOpcionMensaje.Value, out DAOOpcionMensaje? opcion)
            ? opcion.Descripcion
            : null;
    }

    private async Task MarcarProcesadosAsync(
        IReadOnlyList<long> idsProcesamientosInternosMensaje,
        CancellationToken cancellationToken)
    {
        await using IUnitOfWorkScope alcanceUnitOfWork = unitOfWorkFactory.Crear();
        IUnitOfWork unitOfWork = alcanceUnitOfWork.UnitOfWork;
        List<DAOProcesamientoInternoMensaje> procesamientos = await unitOfWork.ProcesamientoInternoMensajeRepositorio.Get()
            .Where(procesamiento => idsProcesamientosInternosMensaje.Contains(procesamiento.ID))
            .ToListAsync(cancellationToken);

        DateTime fechaProcesado = DateTime.Now;
        foreach (DAOProcesamientoInternoMensaje procesamiento in procesamientos)
        {
            procesamiento.IDEstadoProcesamientoInternoMensaje = EstadoProcesado;
            procesamiento.FechaProcesado = fechaProcesado;
            procesamiento.Error = null;
            unitOfWork.ProcesamientoInternoMensajeRepositorio.Actualizar(procesamiento);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task MarcarErroresAsync(
        IReadOnlyList<long> idsProcesamientosInternosMensaje,
        string error,
        CancellationToken cancellationToken,
        DatosProcesamientoMensaje? datosLimiteIteraciones = null,
        ResultadoContextoConversacion? resultadoLimiteIteraciones = null)
    {
        bool registrarNotificacion = datosLimiteIteraciones is not null
            && resultadoLimiteIteraciones is not null;
        const string nombrePuntoGuardado = "notificacion_limite_iteraciones";

        await using IUnitOfWorkScope alcanceUnitOfWork = unitOfWorkFactory.Crear();
        IUnitOfWork unitOfWork = alcanceUnitOfWork.UnitOfWork;
        bool transaccionActiva = false;

        if (registrarNotificacion)
        {
            await unitOfWork.BeginTransactionAsync(cancellationToken);
            transaccionActiva = true;
        }

        try
        {
            List<DAOProcesamientoInternoMensaje> procesamientos = await unitOfWork.ProcesamientoInternoMensajeRepositorio.Get()
                .Where(procesamiento => idsProcesamientosInternosMensaje.Contains(procesamiento.ID))
                .ToListAsync(cancellationToken);

            foreach (DAOProcesamientoInternoMensaje procesamiento in procesamientos)
            {
                procesamiento.IDEstadoProcesamientoInternoMensaje = EstadoError;
                procesamiento.Intentos++;
                procesamiento.Error = error;
                unitOfWork.ProcesamientoInternoMensajeRepositorio.Actualizar(procesamiento);
            }
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (registrarNotificacion)
            {
                await unitOfWork.CrearPuntoGuardadoAsync(nombrePuntoGuardado, cancellationToken);
                try
                {
                    SolicitudRegistroNotificacionAdministrador solicitud =
                        CrearSolicitudNotificacionLimiteIteraciones(
                            datosLimiteIteraciones!,
                            resultadoLimiteIteraciones!);
                    DAONotificacionAdministrador notificacion =
                        RegistroNotificacionAdministrador.Crear(solicitud);

                    await unitOfWork.NotificacionAdministradorRepositorio.AgregarAsync(
                        notificacion,
                        cancellationToken);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                    await unitOfWork.LiberarPuntoGuardadoAsync(
                        nombrePuntoGuardado,
                        cancellationToken);
                }
                catch (Exception excepcionNotificacion)
                {
                    logger.LogError(
                        excepcionNotificacion,
                        "Fallo el alta de la notificacion '{TipoNotificacion}' del lote. Los procesamientos se conservan en error. IDsProcesamientosInternosMensaje={IDsProcesamientosInternosMensaje}, IDConversacion={IDConversacion}, IDLineaConversacion={IDLineaConversacion}",
                        TipoNotificacionAdministradorConstante.LimiteIteracionesAlcanzado,
                        string.Join(",", datosLimiteIteraciones!.IDsProcesamientosInternosMensaje),
                        datosLimiteIteraciones.IDConversacion,
                        datosLimiteIteraciones.IDLineaConversacion);
                    await unitOfWork.RevertirAPuntoGuardadoAsync(
                        nombrePuntoGuardado,
                        cancellationToken);
                }

                await unitOfWork.CommitTransactionAsync(cancellationToken);
                transaccionActiva = false;
            }
        }
        catch
        {
            if (transaccionActiva)
            {
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
            }

            throw;
        }
    }

    private static SolicitudRegistroNotificacionAdministrador CrearSolicitudNotificacionLimiteIteraciones(
        DatosProcesamientoMensaje datos,
        ResultadoContextoConversacion resultado)
    {
        MensajeEntranteContexto ultimoMensaje = datos.UltimoMensaje;
        string remitente = ultimoMensaje.TelefonoOrigen ?? string.Empty;
        int maximoIteraciones = resultado.MaximoIteraciones ?? 0;
        string resumen = "Se alcanzó el máximo de "
            + maximoIteraciones.ToString(CultureInfo.InvariantCulture)
            + " iteraciones sin responder en la conversación "
            + datos.IDConversacion.ToString(CultureInfo.InvariantCulture)
            + " ("
            + remitente
            + ")";

        List<DatoNotificacionAdministrador> datosNotificacion =
        [
            new("id_conversacion", datos.IDConversacion.ToString(CultureInfo.InvariantCulture)),
            new("id_linea_conversacion", datos.IDLineaConversacion.ToString(CultureInfo.InvariantCulture)),
            new("ids_mensajes", string.Join(",", datos.IDsMensajes)),
            new("ids_procesamientos", string.Join(",", datos.IDsProcesamientosInternosMensaje)),
            new("maximo_iteraciones", maximoIteraciones.ToString(CultureInfo.InvariantCulture)),
            new("remitente", remitente),
            new("ultimo_mensaje", Recortar(ultimoMensaje.Contenido, 500))
        ];

        if (!string.IsNullOrWhiteSpace(resultado.UltimaAccionDecidida))
        {
            datosNotificacion.Add(new DatoNotificacionAdministrador(
                "ultima_accion_decidida",
                resultado.UltimaAccionDecidida));
        }

        return new SolicitudRegistroNotificacionAdministrador
        {
            Tipo = TipoNotificacionAdministradorConstante.LimiteIteracionesAlcanzado,
            Resumen = resumen,
            IDConversacion = datos.IDConversacion,
            IDMensaje = ultimoMensaje.IDMensaje,
            Datos = datosNotificacion
        };
    }

    private static string Recortar(string? texto, int longitudMaxima)
    {
        if (string.IsNullOrEmpty(texto))
        {
            return string.Empty;
        }

        return texto.Length <= longitudMaxima
            ? texto
            : texto[..longitudMaxima];
    }

    private static IReadOnlyList<long> ValidarIDsProcesamientos(
        IReadOnlyList<long> idsProcesamientosInternosMensaje)
    {
        ArgumentNullException.ThrowIfNull(idsProcesamientosInternosMensaje);

        List<long> ids = idsProcesamientosInternosMensaje
            .Distinct()
            .ToList();
        if (ids.Count == 0 || ids.Any(id => id <= 0))
        {
            throw new ArgumentException(
                "El lote debe contener identificadores de procesamiento validos.",
                nameof(idsProcesamientosInternosMensaje));
        }

        return ids;
    }

    private class DatosProcesamientoMensaje
    {
        public long IDMensaje { get; init; }
        public required IReadOnlyList<long> IDsMensajes { get; init; }
        public required MensajeEntranteContexto UltimoMensaje { get; init; }
        public required IReadOnlyList<long> IDsProcesamientosInternosMensaje { get; init; }
        public long IDConversacion { get; init; }
        public long IDLineaConversacion { get; init; }
        public required SolicitudContextoConversacion SolicitudContexto { get; init; }
    }

    private sealed class LimiteIteracionesContextoException : InvalidOperationException
    {
        public LimiteIteracionesContextoException(
            string mensaje,
            ResultadoContextoConversacion resultado)
            : base(mensaje)
        {
            Resultado = resultado;
        }

        public ResultadoContextoConversacion Resultado { get; }
    }

    private sealed class ArchivoMensajeLote
    {
        public long IDMensaje { get; init; }
        public required ArchivoMensajeContexto Archivo { get; init; }
    }
}
