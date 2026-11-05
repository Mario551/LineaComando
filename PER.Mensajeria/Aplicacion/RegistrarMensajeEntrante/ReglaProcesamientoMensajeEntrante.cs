using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;

/// <summary>
/// Regla vigente: los mensajes no soportados se notifican al administrador, las
/// reacciones solo se registran (salvo que la configuracion pida orquestarlas) y
/// el resto se orquesta.
/// </summary>
public class ReglaProcesamientoMensajeEntrante : IReglaProcesamientoMensajeEntrante
{
    private readonly ConfiguracionTiposMensajeEntrada configuracion;

    public ReglaProcesamientoMensajeEntrante()
        : this(new ConfiguracionTiposMensajeEntrada())
    {
    }

    public ReglaProcesamientoMensajeEntrante(ConfiguracionTiposMensajeEntrada configuracion)
    {
        this.configuracion = configuracion
            ?? throw new ArgumentNullException(nameof(configuracion));
    }

    public AccionProcesamientoMensajeEntrante ObtenerAccion(string tipoMensaje)
    {
        return tipoMensaje switch
        {
            TipoMensajeConstante.NoSoportado => AccionProcesamientoMensajeEntrante.NotificarAdministrador,
            TipoMensajeConstante.Reaccion when !configuracion.OrquestarReacciones =>
                AccionProcesamientoMensajeEntrante.Ninguna,
            _ => AccionProcesamientoMensajeEntrante.Orquestar
        };
    }
}
