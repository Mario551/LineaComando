using PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo;

public class ConvertidorMensajeEntranteInfobipServicio :
    IConvertidorMensajeEntranteInfobipServicio
{
    private readonly IReadOnlyDictionary<string, IEstrategiaConversionMensajeInfobip> estrategias;
    private readonly IEstrategiaConversionMensajeInfobip estrategiaPorDefecto;
    private readonly ConfiguracionTiposMensajeEntrada configuracion;

    public ConvertidorMensajeEntranteInfobipServicio(
        IEnumerable<IEstrategiaConversionMensajeInfobip> estrategias,
        ConfiguracionTiposMensajeEntrada? configuracion = null)
    {
        ArgumentNullException.ThrowIfNull(estrategias);
        this.configuracion = configuracion ?? new ConfiguracionTiposMensajeEntrada();

        Dictionary<string, IEstrategiaConversionMensajeInfobip> indice =
            new(StringComparer.Ordinal);
        IEstrategiaConversionMensajeInfobip? porDefecto = null;

        foreach (IEstrategiaConversionMensajeInfobip estrategia in estrategias)
        {
            if (estrategia.EsConversionPorDefecto)
            {
                if (porDefecto is not null)
                {
                    throw new InvalidOperationException(
                        $"Las estrategias '{porDefecto.GetType().Name}' y "
                        + $"'{estrategia.GetType().Name}' se declaran ambas como conversion "
                        + "por defecto.");
                }

                porDefecto = estrategia;
            }

            foreach (string tipo in estrategia.TiposInfobip)
            {
                if (indice.TryGetValue(tipo, out IEstrategiaConversionMensajeInfobip? existente))
                {
                    throw new InvalidOperationException(
                        $"El tipo Infobip '{tipo}' lo declaran las estrategias "
                        + $"'{existente.GetType().Name}' y '{estrategia.GetType().Name}'.");
                }

                indice[tipo] = estrategia;
            }
        }

        this.estrategias = indice;
        estrategiaPorDefecto = porDefecto
            ?? throw new InvalidOperationException(
                "No se registro una estrategia de conversion por defecto.");
    }

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        string tipoInfobip = recepcion.InboundMessageInfobip.Type;
        IEstrategiaConversionMensajeInfobip estrategia =
            estrategias.TryGetValue(tipoInfobip, out IEstrategiaConversionMensajeInfobip? encontrada)
                ? encontrada
                : estrategiaPorDefecto;

        ResultadoConversionMensajeEntranteInfobip resultado =
            estrategia.Convertir(recepcion);

        if (!resultado.Convertido || resultado.Solicitud is null)
        {
            return resultado;
        }

        string tipoGenerico = resultado.Solicitud.Mensaje.TipoMensaje;
        if (!configuracion.EstaDesactivado(tipoGenerico))
        {
            return resultado;
        }

        return ConversionNoSoportadoInfobip.ConvertirTipoDesactivado(
            recepcion,
            tipoGenerico);
    }
}
