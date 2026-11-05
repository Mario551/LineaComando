namespace PER.Mensajeria.Aplicacion.EnvioVentana;

using System.Collections.Concurrent;

/// <summary>
/// Registra en memoria las conversaciones en las que ya se convirtio un envio en
/// plantilla fuera de la ventana. Es complementario a la comprobacion de intentos
/// persistidos y evita enviar mas de una plantilla por conversacion cerrada
/// incluso cuando el canal de salida no deja rastro del intento.
/// </summary>
public interface IRegistroPlantillaFueraDeVentanaServicio
{
    /// <summary>
    /// Indica si ya se envio una plantilla en la conversacion despues del ultimo
    /// mensaje entrante. Si no hay entrante, cualquier plantilla previa cuenta.
    /// </summary>
    bool YaEnviada(long idConversacion, DateTime? fechaUltimoMensajeEntrante);

    /// <summary>
    /// Marca la conversacion como atendida con una plantilla en el instante UTC
    /// actual del reloj inyectado.
    /// </summary>
    void MarcarEnviada(long idConversacion);
}

/// <summary>
/// Implementacion en memoria de <see cref="IRegistroPlantillaFueraDeVentanaServicio"/>.
/// Todas las fechas se guardan y comparan en UTC, igual que
/// <c>per_mensajes.fecha_mensaje</c> para los mensajes entrantes.
/// </summary>
public sealed class RegistroPlantillaFueraDeVentanaServicio
    : IRegistroPlantillaFueraDeVentanaServicio
{
    private readonly ConcurrentDictionary<long, DateTime> envios = new();
    private readonly TimeProvider timeProvider;

    public RegistroPlantillaFueraDeVentanaServicio(TimeProvider timeProvider)
    {
        this.timeProvider = timeProvider;
    }

    public bool YaEnviada(long idConversacion, DateTime? fechaUltimoMensajeEntrante)
    {
        if (!envios.TryGetValue(idConversacion, out DateTime fechaEnvioUtc))
        {
            return false;
        }

        if (fechaUltimoMensajeEntrante is null)
        {
            return true;
        }

        // La columna fecha_mensaje se guarda en UTC aunque al leerla llegue con
        // Kind Unspecified; se marca explicitamente para comparar solo sus ticks.
        DateTime fechaEntranteUtc = DateTime.SpecifyKind(
            fechaUltimoMensajeEntrante.Value,
            DateTimeKind.Utc);

        return fechaEnvioUtc > fechaEntranteUtc;
    }

    public void MarcarEnviada(long idConversacion)
    {
        envios[idConversacion] = timeProvider.GetUtcNow().UtcDateTime;
    }
}
