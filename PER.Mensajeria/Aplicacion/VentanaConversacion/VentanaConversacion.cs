namespace PER.Mensajeria.Aplicacion.VentanaConversacion;

using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.UnitOfWork;

/// <summary>Abierta mientras haya un mensaje de entrada de menos de 24 h; los salientes no cuentan.</summary>
public sealed class VentanaConversacion : IVentanaConversacion
{
    public static readonly TimeSpan DuracionVentana = TimeSpan.FromHours(24);

    private readonly IUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan duracionVentana;

    public VentanaConversacion(
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        TimeSpan? duracionVentana = null)
    {
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
        this.duracionVentana = duracionVentana ?? DuracionVentana;
    }

    /// <summary>fecha_mensaje está en hora local, así que se compara con la hora local del TimeProvider.</summary>
    public async Task<EstadoVentanaConversacion> ObtenerEstadoAsync(
        long idConversacion,
        CancellationToken cancellationToken)
    {
        DateTime? fechaUltimoEntrante = await (
            from mensaje in unitOfWork.MensajeRepositorio.GetNoTracking()
            join linea in unitOfWork.LineaConversacionRepositorio.GetNoTracking()
                on mensaje.IDLineaConversacion equals linea.ID
            where linea.IDConversacion == idConversacion
                && mensaje.IDDireccionMensaje == DireccionMensajeConstante.Entrada
            orderby mensaje.FechaMensaje descending, mensaje.ID descending
            select (DateTime?)mensaje.FechaMensaje)
            .FirstOrDefaultAsync(cancellationToken);

        if (fechaUltimoEntrante is null)
        {
            return new EstadoVentanaConversacion(false, null, null);
        }

        DateTime ahora = timeProvider.GetLocalNow().DateTime;
        TimeSpan transcurrido = ahora - fechaUltimoEntrante.Value;
        double horasTranscurridas = Math.Max(0, transcurrido.TotalHours);

        return new EstadoVentanaConversacion(
            transcurrido < duracionVentana,
            fechaUltimoEntrante,
            horasTranscurridas);
    }
}
