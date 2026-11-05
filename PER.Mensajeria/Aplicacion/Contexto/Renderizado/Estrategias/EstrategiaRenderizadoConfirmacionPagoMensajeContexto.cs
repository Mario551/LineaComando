using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Resume una confirmacion de pago.
/// </summary>
public sealed class EstrategiaRenderizadoConfirmacionPagoMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    public IReadOnlyCollection<string> TiposMensaje { get; } =
        [TipoMensajeConstante.ConfirmacionPago];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        DTOConfirmacionPagoMensaje? pago = mensaje.ConfirmacionPago;
        if (pago is null)
        {
            return mensaje.Contenido;
        }

        string importe = FormatoRenderizadoMensajeContexto.Importe(pago.Importe);
        return $"Pago {pago.Estado} de {importe} {pago.Moneda} "
            + $"para la referencia {pago.Referencia}";
    }
}
