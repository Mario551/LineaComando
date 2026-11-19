namespace PER.Mensajeria.Aplicacion.EnvioVentana;

using System.Collections.Concurrent;

/// <summary>Complementa los intentos persistidos cuando el canal no deja rastro del intento.</summary>
public interface IRegistroPlantillaFueraDeVentanaServicio
{
    /// <summary>Sin mensaje entrante cuenta cualquier plantilla previa.</summary>
    bool YaEnviada(long idConversacion, DateTime? fechaUltimoMensajeEntrante);

    void MarcarEnviada(long idConversacion);
}

/// <summary>Fechas en hora local, igual que per_mensajes.fecha_mensaje.</summary>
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
        if (!envios.TryGetValue(idConversacion, out DateTime fechaEnvio))
        {
            return false;
        }

        if (fechaUltimoMensajeEntrante is null)
        {
            return true;
        }

        // fecha_mensaje está en hora local y llega con Kind Unspecified: se compara sin reinterpretarla.
        return fechaEnvio > fechaUltimoMensajeEntrante.Value;
    }

    public void MarcarEnviada(long idConversacion)
    {
        envios[idConversacion] = timeProvider.GetLocalNow().DateTime;
    }
}
