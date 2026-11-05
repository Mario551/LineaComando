namespace PER.Mensajeria.Aplicacion.VentanaConversacion;

using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.UnitOfWork;

/// <summary>
/// Ventana de conversacion de WhatsApp: esta abierta mientras haya un mensaje
/// entrante (direccion <c>entrada</c>) con menos de 24 horas de antiguedad. Los
/// mensajes salientes no cuentan y una conversacion sin entrantes esta cerrada.
/// </summary>
public sealed class VentanaConversacion : IVentanaConversacion
{
    /// <summary>
    /// Duracion estandar de la ventana de conversacion de WhatsApp. Se expone como
    /// constante configurable (por constructor) por si WhatsApp cambia la politica.
    /// </summary>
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

    /// <summary>
    /// La columna <c>fecha_mensaje</c> de un mensaje entrante se guarda en UTC: el
    /// mapeador de Infobip convierte <c>receivedAt</c> a UTC y lo persiste como
    /// <c>timestamp without time zone</c>. Por eso la comparacion usa
    /// <see cref="TimeProvider.GetUtcNow"/> y no la hora local del servidor.
    /// </summary>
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

        DateTime ahora = timeProvider.GetUtcNow().DateTime;
        TimeSpan transcurrido = ahora - fechaUltimoEntrante.Value;
        double horasTranscurridas = Math.Max(0, transcurrido.TotalHours);

        return new EstadoVentanaConversacion(
            transcurrido < duracionVentana,
            fechaUltimoEntrante,
            horasTranscurridas);
    }
}
