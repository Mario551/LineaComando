namespace PER.Mensajeria.Aplicacion.EnvioVentana;

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Aplicacion.VentanaConversacion;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

/// <summary>
/// Marca como <c>bloqueado_ventana</c> un envio que no puede entregarse porque la
/// ventana de 24 h de WhatsApp esta cerrada y registra la notificacion al
/// administrador. El envio bloqueado no se vuelve a encolar ni a reintentar.
/// </summary>
public interface IRegistrarEnvioBloqueadoVentanaAplicacion
{
    Task<ResultadoRegistroEnvioBloqueadoVentana> EjecutarAsync(
        DTOEnvioMensajePendiente mensaje,
        EstadoVentanaConversacion ventana,
        CancellationToken cancellationToken);
}

/// <summary>Resultado de registrar un envio bloqueado por la ventana.</summary>
public sealed class ResultadoRegistroEnvioBloqueadoVentana
{
    /// <summary>El envio ya no estaba pendiente y no se modifico.</summary>
    public bool YaResuelto { get; init; }
}

/// <summary>
/// Implementacion por defecto del bloqueo: mientras no exista una plantilla que
/// permita escribir fuera de la ventana, el envio queda bloqueado y se notifica.
/// </summary>
public sealed class RegistrarEnvioBloqueadoVentanaAplicacion
    : IRegistrarEnvioBloqueadoVentanaAplicacion
{
    /// <summary>Motivo que se guarda en el envio bloqueado.</summary>
    public const string ErrorBloqueadoVentana =
        "No se envió el mensaje: la ventana de 24 h de WhatsApp está cerrada.";

    /// <summary>Longitud maxima del extracto del contenido en la notificacion.</summary>
    public const int LongitudMaximaExtracto = 200;

    private readonly IUnitOfWork unitOfWork;

    public RegistrarEnvioBloqueadoVentanaAplicacion(IUnitOfWork unitOfWork)
    {
        this.unitOfWork = unitOfWork;
    }

    public async Task<ResultadoRegistroEnvioBloqueadoVentana> EjecutarAsync(
        DTOEnvioMensajePendiente mensaje,
        EstadoVentanaConversacion ventana,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        ArgumentNullException.ThrowIfNull(ventana);

        DAOEnvioMensaje envio = await unitOfWork.EnvioMensajeRepositorio.Get()
            .SingleAsync(
                envioActual => envioActual.ID == mensaje.IDEnvioMensaje,
                cancellationToken);

        if (envio.IDEstadoEnvioMensaje != EstadoEnvioMensajeConstante.Pendiente)
        {
            unitOfWork.EnvioMensajeRepositorio.LiberarRastreo(envio);
            return new ResultadoRegistroEnvioBloqueadoVentana
            {
                YaResuelto = true
            };
        }

        DateTime fecha = DateTime.Now;
        envio.Intentos++;
        envio.FechaUltimoIntento = fecha;
        envio.IDEstadoEnvioMensaje = EstadoEnvioMensajeConstante.BloqueadoVentana;
        envio.Error = ErrorBloqueadoVentana;
        envio.FechaEnviado = null;

        DAONotificacionAdministrador notificacion = RegistroNotificacionAdministrador.Crear(
            new SolicitudRegistroNotificacionAdministrador
            {
                Tipo = TipoNotificacionAdministradorConstante.EnvioBloqueadoVentana,
                Resumen = "Envío bloqueado por la ventana de 24 h",
                IDConversacion = mensaje.Mensaje.IDConversacion,
                IDMensaje = envio.IDMensaje,
                FechaCreacion = fecha,
                Datos =
                [
                    new DatoNotificacionAdministrador(
                        "conversacion",
                        mensaje.Mensaje.IDConversacion.ToString(CultureInfo.InvariantCulture)),
                    new DatoNotificacionAdministrador(
                        "mensaje",
                        envio.IDMensaje.ToString(CultureInfo.InvariantCulture)),
                    new DatoNotificacionAdministrador(
                        "envio",
                        envio.ID.ToString(CultureInfo.InvariantCulture)),
                    new DatoNotificacionAdministrador(
                        "destinatario",
                        mensaje.IdentificadorDestinatario),
                    new DatoNotificacionAdministrador(
                        "fechaUltimoEntrante",
                        ventana.FechaUltimoMensajeEntrante?.ToString(
                            "O",
                            CultureInfo.InvariantCulture) ?? string.Empty),
                    new DatoNotificacionAdministrador(
                        "horasTranscurridas",
                        ventana.HorasTranscurridas?.ToString(
                            "0.##",
                            CultureInfo.InvariantCulture) ?? string.Empty),
                    new DatoNotificacionAdministrador(
                        "tipoMensaje",
                        mensaje.Mensaje.TipoMensaje),
                    new DatoNotificacionAdministrador(
                        "extractoContenido",
                        ObtenerExtracto(mensaje.Mensaje.Contenido))
                ]
            });

        unitOfWork.EnvioMensajeRepositorio.Actualizar(envio);
        await unitOfWork.NotificacionAdministradorRepositorio.AgregarAsync(
            notificacion,
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        unitOfWork.EnvioMensajeRepositorio.LiberarRastreo(envio);

        return new ResultadoRegistroEnvioBloqueadoVentana
        {
            YaResuelto = false
        };
    }

    private static string ObtenerExtracto(string? contenido)
    {
        string texto = (contenido ?? string.Empty).Trim();

        return texto.Length <= LongitudMaximaExtracto
            ? texto
            : texto[..LongitudMaximaExtracto];
    }
}
