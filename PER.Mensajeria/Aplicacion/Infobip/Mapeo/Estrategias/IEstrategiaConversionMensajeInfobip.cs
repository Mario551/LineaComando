using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

public interface IEstrategiaConversionMensajeInfobip
{
    IReadOnlyCollection<string> TiposInfobip { get; }

    /// <summary>Debe haber exactamente una estrategia por defecto.</summary>
    bool EsConversionPorDefecto => false;

    ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion);
}
