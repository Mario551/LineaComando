using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Resume un pedido del catalogo con sus productos y la nota del usuario.
/// </summary>
public sealed class EstrategiaRenderizadoPedidoMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    public IReadOnlyCollection<string> TiposMensaje { get; } = [TipoMensajeConstante.Pedido];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        DTOPedidoMensaje? pedido = mensaje.Pedido;
        if (pedido is null)
        {
            return mensaje.Contenido;
        }

        List<string> productos = pedido.Productos
            .OrderBy(producto => producto.Orden)
            .Select(DescribirProducto)
            .ToList();

        string texto = $"Envió un pedido del catálogo {pedido.IdentificadorCatalogo}: "
            + string.Join("; ", productos);

        if (!string.IsNullOrWhiteSpace(mensaje.Contenido))
        {
            texto += $". Nota: «{mensaje.Contenido}»";
        }

        return texto;
    }

    private static string DescribirProducto(DTOProductoPedidoMensaje producto)
    {
        string precio = FormatoRenderizadoMensajeContexto.Importe(producto.PrecioUnitario);
        return $"{producto.Cantidad} × {producto.IdentificadorProducto} "
            + $"({precio} {producto.Moneda} c/u)";
    }
}
