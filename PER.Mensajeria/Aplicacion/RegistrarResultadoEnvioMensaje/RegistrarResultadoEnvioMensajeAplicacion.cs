namespace PER.Mensajeria.Aplicacion.RegistrarResultadoEnvioMensaje;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

public class RegistrarResultadoEnvioMensajeAplicacion : IRegistrarResultadoEnvioMensajeAplicacion
{
    private const string EstadoPendiente = "pendiente";
    private const string EstadoEnviado = "enviado";
    private const string EstadoFallido = "fallido";

    private readonly IUnitOfWork unitOfWork;
    private readonly ILogger<RegistrarResultadoEnvioMensajeAplicacion>? logger;

    public RegistrarResultadoEnvioMensajeAplicacion(
        IUnitOfWork unitOfWork,
        ILogger<RegistrarResultadoEnvioMensajeAplicacion>? logger = null)
    {
        this.unitOfWork = unitOfWork;
        this.logger = logger;
    }

    public async Task EjecutarAsync(
        DTOResultadoEnvioMensaje resultado,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resultado);

        if (resultado.IDEnvioMensaje <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(resultado),
                "El identificador del envio debe ser mayor que cero.");
        }

        if (resultado.Estado is not EstadoEnviado and not EstadoFallido)
        {
            throw new InvalidOperationException(
                $"El estado de envio '{resultado.Estado}' no es soportado.");
        }

        DAOEnvioMensaje envio = await unitOfWork.EnvioMensajeRepositorio.Get()
            .SingleAsync(envioActual => envioActual.ID == resultado.IDEnvioMensaje, cancellationToken);

        if (envio.IDEstadoEnvioMensaje != EstadoPendiente)
        {
            unitOfWork.EnvioMensajeRepositorio.LiberarRastreo(envio);
            return;
        }

        DateTime fecha = DateTime.Now;
        envio.Intentos++;
        envio.FechaUltimoIntento = fecha;
        envio.IDEstadoEnvioMensaje = resultado.Estado;

        if (resultado.Estado == EstadoEnviado)
        {
            envio.Error = null;
            envio.FechaEnviado = fecha;
        }
        else
        {
            envio.Error = string.IsNullOrWhiteSpace(resultado.Error)
                ? "Error al enviar mensaje."
                : resultado.Error;
            envio.FechaEnviado = null;
        }

        DAOMensaje? mensajeActualizado = await ActualizarIdentificadorExternoMensajeAsync(
            envio.IDMensaje,
            resultado,
            cancellationToken);

        unitOfWork.EnvioMensajeRepositorio.Actualizar(envio);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        unitOfWork.EnvioMensajeRepositorio.LiberarRastreo(envio);

        if (mensajeActualizado is not null)
        {
            unitOfWork.MensajeRepositorio.LiberarRastreo(mensajeActualizado);
        }
    }

    private async Task<DAOMensaje?> ActualizarIdentificadorExternoMensajeAsync(
        long idMensaje,
        DTOResultadoEnvioMensaje resultado,
        CancellationToken cancellationToken)
    {
        if (resultado.Estado != EstadoEnviado
            || string.IsNullOrWhiteSpace(resultado.IdentificadorExternoMensaje))
        {
            return null;
        }

        string identificadorExterno = resultado.IdentificadorExternoMensaje;
        DAOMensaje? mensaje = await unitOfWork.MensajeRepositorio.Get()
            .SingleOrDefaultAsync(
                mensajeActual => mensajeActual.ID == idMensaje,
                cancellationToken);

        if (mensaje is null)
        {
            logger?.LogWarning(
                "No se encontro el mensaje {IDMensaje} para guardar el identificador externo {IdentificadorExternoMensaje}.",
                idMensaje,
                identificadorExterno);
            return null;
        }

        if (string.IsNullOrWhiteSpace(mensaje.IdentificadorExternoMensaje))
        {
            mensaje.IdentificadorExternoMensaje = identificadorExterno;
            return mensaje;
        }

        if (!string.Equals(
            mensaje.IdentificadorExternoMensaje,
            identificadorExterno,
            StringComparison.Ordinal))
        {
            logger?.LogWarning(
                "El mensaje {IDMensaje} ya tenia el identificador externo {IdentificadorActual}; no se sobrescribe con {IdentificadorNuevo}.",
                idMensaje,
                mensaje.IdentificadorExternoMensaje,
                identificadorExterno);
        }

        return mensaje;
    }
}
