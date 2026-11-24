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

        DateTime fecha = DateTime.Now;
        bool enviado = resultado.Estado == EstadoEnviado;
        string? error = enviado
            ? null
            : string.IsNullOrWhiteSpace(resultado.Error) ? "Error al enviar mensaje." : resultado.Error;
        DateTime? fechaEnviado = enviado ? fecha : null;

        // Condicional: si el canal o un informe de entrega ya lo avanzaron, no se retrocede ni se cuenta otro intento.
        await unitOfWork.EnvioMensajeRepositorio.Get()
            .Where(envio => envio.ID == resultado.IDEnvioMensaje
                && envio.IDEstadoEnvioMensaje == EstadoPendiente)
            .ExecuteUpdateAsync(
                actualizacion => actualizacion
                    .SetProperty(envio => envio.IDEstadoEnvioMensaje, resultado.Estado)
                    .SetProperty(envio => envio.Intentos, envio => envio.Intentos + 1)
                    .SetProperty(envio => envio.FechaUltimoIntento, fecha)
                    .SetProperty(envio => envio.FechaEnviado, fechaEnviado)
                    .SetProperty(envio => envio.Error, error),
                cancellationToken);

        long? idMensaje = await unitOfWork.EnvioMensajeRepositorio.GetNoTracking()
            .Where(envio => envio.ID == resultado.IDEnvioMensaje)
            .Select(envio => (long?)envio.IDMensaje)
            .SingleOrDefaultAsync(cancellationToken);

        if (idMensaje is null)
        {
            throw new InvalidOperationException(
                $"No existe el envio {resultado.IDEnvioMensaje}.");
        }

        DAOMensaje? mensajeActualizado = await ActualizarIdentificadorExternoMensajeAsync(
            idMensaje.Value,
            resultado,
            cancellationToken);

        if (mensajeActualizado is not null)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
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

        unitOfWork.MensajeRepositorio.LiberarRastreo(mensaje);
        return null;
    }
}
