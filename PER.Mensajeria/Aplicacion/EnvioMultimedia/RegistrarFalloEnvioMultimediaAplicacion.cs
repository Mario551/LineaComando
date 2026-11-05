using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.EnvioMultimedia;

/// <summary>
/// Aplica la politica de fallos de los mensajes con multimedia usando el contador
/// persistido en <see cref="DAOEnvioMensaje.Intentos"/>. El primer fallo deja el
/// envio pendiente para reintentarlo al final de la cola; el segundo lo marca
/// fallido y registra la notificacion <c>envio_multimedia_fallido</c>.
/// </summary>
public sealed class RegistrarFalloEnvioMultimediaAplicacion
    : IRegistrarFalloEnvioMultimediaAplicacion
{
    private const string EstadoPendiente = EstadoEnvioMensajeConstante.Pendiente;
    private const string EstadoFallido = EstadoEnvioMensajeConstante.Fallido;

    private readonly IUnitOfWork unitOfWork;

    public RegistrarFalloEnvioMultimediaAplicacion(IUnitOfWork unitOfWork)
    {
        this.unitOfWork = unitOfWork;
    }

    public async Task<ResultadoRegistroFalloEnvioMultimedia> EjecutarAsync(
        DTOEnvioMensajePendiente mensaje,
        string error,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        DAOEnvioMensaje envio = await unitOfWork.EnvioMensajeRepositorio.Get()
            .SingleAsync(
                envioActual => envioActual.ID == mensaje.IDEnvioMensaje,
                cancellationToken);

        if (envio.IDEstadoEnvioMensaje != EstadoPendiente)
        {
            unitOfWork.EnvioMensajeRepositorio.LiberarRastreo(envio);
            return new ResultadoRegistroFalloEnvioMultimedia
            {
                YaResuelto = true,
                Intentos = envio.Intentos
            };
        }

        string errorActual = string.IsNullOrWhiteSpace(error)
            ? "Error al enviar el mensaje multimedia."
            : error;
        string? errorIntentoAnterior = envio.Error;
        int intentosPrevios = envio.Intentos;
        DateTime fecha = DateTime.Now;

        envio.Intentos = intentosPrevios + 1;
        envio.FechaUltimoIntento = fecha;
        envio.Error = errorActual;

        if (intentosPrevios == 0)
        {
            unitOfWork.EnvioMensajeRepositorio.Actualizar(envio);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            unitOfWork.EnvioMensajeRepositorio.LiberarRastreo(envio);

            return new ResultadoRegistroFalloEnvioMultimedia
            {
                Reintentar = true,
                Intentos = envio.Intentos
            };
        }

        envio.IDEstadoEnvioMensaje = EstadoFallido;
        envio.FechaEnviado = null;

        string proveedor = ObtenerPrimerValor(
            mensaje.Mensaje.Archivos.Select(archivo => archivo.ProveedorAlmacenamiento));
        string clave = ObtenerPrimerValor(
            mensaje.Mensaje.Archivos.Select(archivo => archivo.UbicacionArchivo));
        string identificador = ObtenerPrimerValor(
            mensaje.Mensaje.Archivos
                .Select(archivo => archivo.IdentificadorExternoArchivo)
                .Where(valor => !string.IsNullOrWhiteSpace(valor))!);

        DAONotificacionAdministrador notificacion = RegistroNotificacionAdministrador.Crear(
            new SolicitudRegistroNotificacionAdministrador
            {
                Tipo = TipoNotificacionAdministradorConstante.EnvioMultimediaFallido,
                Resumen = "No se pudo enviar la multimedia de un mensaje.",
                IDConversacion = mensaje.Mensaje.IDConversacion,
                IDMensaje = envio.IDMensaje,
                FechaCreacion = fecha,
                Datos =
                [
                    new DatoNotificacionAdministrador(
                        "envio",
                        envio.ID.ToString(CultureInfo.InvariantCulture)),
                    new DatoNotificacionAdministrador(
                        "mensaje",
                        envio.IDMensaje.ToString(CultureInfo.InvariantCulture)),
                    new DatoNotificacionAdministrador(
                        "conversacion",
                        mensaje.Mensaje.IDConversacion.ToString(CultureInfo.InvariantCulture)),
                    new DatoNotificacionAdministrador("proveedor", proveedor),
                    new DatoNotificacionAdministrador("clave", clave),
                    new DatoNotificacionAdministrador(
                        "identificadorMultimedia",
                        identificador),
                    new DatoNotificacionAdministrador(
                        "errorIntento1",
                        errorIntentoAnterior ?? string.Empty),
                    new DatoNotificacionAdministrador("errorIntento2", errorActual),
                    new DatoNotificacionAdministrador(
                        "intentos",
                        envio.Intentos.ToString(CultureInfo.InvariantCulture))
                ]
            });

        unitOfWork.EnvioMensajeRepositorio.Actualizar(envio);
        await unitOfWork.NotificacionAdministradorRepositorio.AgregarAsync(
            notificacion,
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        unitOfWork.EnvioMensajeRepositorio.LiberarRastreo(envio);

        return new ResultadoRegistroFalloEnvioMultimedia
        {
            Reintentar = false,
            Intentos = envio.Intentos
        };
    }

    private static string ObtenerPrimerValor(IEnumerable<string?> valores)
    {
        return valores.FirstOrDefault(valor => !string.IsNullOrWhiteSpace(valor)) ?? string.Empty;
    }
}
