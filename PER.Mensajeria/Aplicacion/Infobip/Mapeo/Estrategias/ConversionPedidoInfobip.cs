using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Convierte un mensaje <c>ORDER</c> de Infobip en un pedido generico con sus
/// productos ordenados por el indice que envia el proveedor.
/// </summary>
public class ConversionPedidoInfobip : IEstrategiaConversionMensajeInfobip
{
    public IReadOnlyCollection<string> TiposInfobip { get; } = ["ORDER"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        OrderMessageInfobip? pedido = mensaje.OrderMessageInfobip;

        if (pedido is null)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion ORDER no contiene su detalle persistido.");
        }

        if (pedido.OrderProductItemsInfobip.Count == 0)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion ORDER no contiene productos.");
        }

        List<DTOProductoPedidoMensaje> productos = pedido.OrderProductItemsInfobip
            .OrderBy(producto => producto.ProductItemIndex)
            .Select((producto, indice) => ConvertirProducto(producto, indice + 1))
            .ToList();

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensajeConstante.Pedido,
                pedido.Text,
                [],
                pedido: new DTOPedidoMensaje
                {
                    IdentificadorCatalogo = pedido.CatalogId,
                    Productos = productos
                }));
    }

    private static DTOProductoPedidoMensaje ConvertirProducto(
        OrderProductItemInfobip origen,
        int orden)
    {
        return new DTOProductoPedidoMensaje
        {
            Orden = orden,
            IdentificadorProducto = origen.ProductRetailerId,
            Cantidad = origen.Quantity,
            PrecioUnitario = origen.ItemPrice,
            Moneda = origen.Currency
        };
    }
}
