namespace PER.Mensajeria.Aplicacion.ObtenerMensajeSalidaPendiente;

using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

public class ObtenerMensajeSalidaPendienteAplicacion : IObtenerMensajeSalidaPendienteAplicacion
{
    private const string EstadoPendiente = "pendiente";

    private readonly IUnitOfWork unitOfWork;

    public ObtenerMensajeSalidaPendienteAplicacion(IUnitOfWork unitOfWork)
    {
        this.unitOfWork = unitOfWork;
    }

    public async Task<DTOEnvioMensajePendiente?> EjecutarAsync(
        long idEnvioMensaje,
        CancellationToken cancellationToken)
    {
        IQueryable<DatosEnvioPendiente> consulta =
            from envio in unitOfWork.EnvioMensajeRepositorio.GetNoTracking()
            join mensaje in unitOfWork.MensajeRepositorio.GetNoTracking()
                on envio.IDMensaje equals mensaje.ID
            join linea in unitOfWork.LineaConversacionRepositorio.GetNoTracking()
                on mensaje.IDLineaConversacion equals linea.ID
            join conversacion in unitOfWork.ConversacionRepositorio.GetNoTracking()
                on linea.IDConversacion equals conversacion.ID
            join cuenta in unitOfWork.CuentaCanalRepositorio.GetNoTracking()
                on conversacion.IDCuentaCanal equals cuenta.ID
            join canal in unitOfWork.CanalComunicacionRepositorio.GetNoTracking()
                on cuenta.IDCanalComunicacion equals canal.ID
            where envio.ID == idEnvioMensaje
                && envio.IDEstadoEnvioMensaje == EstadoPendiente
            select new DatosEnvioPendiente
            {
                IDEnvioMensaje = envio.ID,
                IDMensaje = mensaje.ID,
                IDConversacion = conversacion.ID,
                IDLineaConversacion = linea.ID,
                Canal = canal.Canal,
                Cuenta = cuenta.Cuenta,
                TipoMensaje = mensaje.IDTipoMensaje,
                TelefonoOrigen = mensaje.TelefonoOrigen,
                TelefonoDestino = mensaje.TelefonoDestino,
                Contenido = mensaje.Contenido,
                FechaMensaje = mensaje.FechaMensaje
            };

        DatosEnvioPendiente? datos = await consulta.SingleOrDefaultAsync(cancellationToken);
        if (datos is null)
        {
            return null;
        }

        List<DatosDestinatario> destinatarios = await (
            from conversacionParticipante in unitOfWork.ConversacionParticipanteRepositorio.GetNoTracking()
            join participante in unitOfWork.ParticipanteConversacionRepositorio.GetNoTracking()
                on conversacionParticipante.IDParticipanteConversacion equals participante.ID
            where conversacionParticipante.IDConversacion == datos.IDConversacion
                && conversacionParticipante.Activo
                && participante.IDTipoParticipanteConversacion == "telefono"
            orderby conversacionParticipante.ID
            select new DatosDestinatario
            {
                Tipo = participante.IDTipoParticipanteConversacion,
                Identificador = participante.IdentificadorParticipante
            })
            .ToListAsync(cancellationToken);

        if (destinatarios.Count != 1)
        {
            throw new InvalidOperationException(
                $"La conversación {datos.IDConversacion} debe tener exactamente un participante activo de tipo teléfono para enviar por WhatsApp.");
        }

        List<DTOArchivoMensaje> archivos = await unitOfWork.ArchivoMensajeRepositorio.GetNoTracking()
            .Where(archivo => archivo.IDMensaje == datos.IDMensaje)
            .OrderBy(archivo => archivo.ID)
            .Select(archivo => new DTOArchivoMensaje
            {
                NombreArchivo = archivo.NombreArchivo,
                TipoContenido = archivo.IDTipoContenidoArchivo,
                TamanoBytes = archivo.TamanoBytes,
                UbicacionArchivo = archivo.UbicacionArchivo,
                ProveedorAlmacenamiento = archivo.ProveedorAlmacenamiento,
                IdentificadorExternoArchivo = archivo.IdentificadorExternoArchivo
            })
            .ToListAsync(cancellationToken);

        DTOMensajeInteractivoSaliente? interactivo = await unitOfWork.MensajeInteractivoRepositorio.GetNoTracking()
            .Where(interactivoActual => interactivoActual.IDMensaje == datos.IDMensaje)
            .Select(interactivoActual => new DTOMensajeInteractivoSaliente
            {
                Encabezado = interactivoActual.Encabezado,
                Pie = interactivoActual.Pie,
                TextoBoton = interactivoActual.TextoBoton
            })
            .SingleOrDefaultAsync(cancellationToken);

        List<DTOOpcionMensajeSaliente> opciones = await unitOfWork.OpcionMensajeRepositorio.GetNoTracking()
            .Where(opcion => opcion.IDMensaje == datos.IDMensaje)
            .OrderBy(opcion => opcion.Orden)
            .ThenBy(opcion => opcion.ID)
            .Select(opcion => new DTOOpcionMensajeSaliente
            {
                Orden = opcion.Orden,
                Seccion = opcion.Seccion,
                Identificador = opcion.Identificador,
                Titulo = opcion.Titulo,
                Descripcion = opcion.Descripcion
            })
            .ToListAsync(cancellationToken);

        List<DAOContacto> contactos = await unitOfWork.ContactoRepositorio.GetNoTracking()
            .Where(contacto => contacto.IDMensaje == datos.IDMensaje)
            .OrderBy(contacto => contacto.Orden)
            .ThenBy(contacto => contacto.ID)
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

        return new DTOEnvioMensajePendiente
        {
            IDEnvioMensaje = datos.IDEnvioMensaje,
            Canal = datos.Canal,
            Cuenta = datos.Cuenta,
            TipoDestinatario = destinatarios[0].Tipo,
            IdentificadorDestinatario = destinatarios[0].Identificador,
            Mensaje = new DTOMensajeSaliente
            {
                IDConversacion = datos.IDConversacion,
                IDLineaConversacion = datos.IDLineaConversacion,
                TipoMensaje = datos.TipoMensaje,
                TelefonoOrigen = datos.TelefonoOrigen,
                TelefonoDestino = datos.TelefonoDestino,
                Contenido = datos.Contenido,
                FechaMensaje = datos.FechaMensaje,
                Archivos = archivos,
                Interactivo = interactivo,
                Opciones = opciones,
                Contactos = contactos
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
                    .ToList()
            }
        };
    }

    private sealed class DatosDestinatario
    {
        public required string Tipo { get; init; }
        public required string Identificador { get; init; }
    }

    private sealed class DatosEnvioPendiente
    {
        public long IDEnvioMensaje { get; init; }
        public long IDMensaje { get; init; }
        public long IDConversacion { get; init; }
        public long IDLineaConversacion { get; init; }
        public required string Canal { get; init; }
        public required string Cuenta { get; init; }
        public required string TipoMensaje { get; init; }
        public string? TelefonoOrigen { get; init; }
        public string? TelefonoDestino { get; init; }
        public string? Contenido { get; init; }
        public DateTime FechaMensaje { get; init; }
    }
}
