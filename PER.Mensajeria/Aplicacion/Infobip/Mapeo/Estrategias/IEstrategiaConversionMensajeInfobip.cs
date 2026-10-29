using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Convierte un tipo concreto de mensaje de Infobip al modelo generico de mensaje
/// entrante. Cada estrategia declara los tipos de Infobip que atiende.
/// </summary>
public interface IEstrategiaConversionMensajeInfobip
{
    /// <summary>Tipos de Infobip que atiende la estrategia.</summary>
    IReadOnlyCollection<string> TiposInfobip { get; }

    /// <summary>
    /// Indica si es la estrategia que se usa cuando ningun tipo coincide. Debe haber
    /// exactamente una estrategia por defecto registrada.
    /// </summary>
    bool EsConversionPorDefecto => false;

    ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion);
}
