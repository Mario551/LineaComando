using System.Globalization;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Convierte una confirmacion de pago interactiva de Infobip. El importe se calcula
/// con la convencion de Meta: <c>Value / Offset</c>.
/// </summary>
public class ConversionConfirmacionPagoInfobip : IEstrategiaConversionMensajeInfobip
{
    public IReadOnlyCollection<string> TiposInfobip { get; } =
        ["INTERACTIVE_PAYMENT_CONFIRMATION"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        PaymentConfirmationMessageInfobip? pago =
            mensaje.PaymentConfirmationMessageInfobip;

        if (pago is null)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion INTERACTIVE_PAYMENT_CONFIRMATION no contiene su detalle persistido.");
        }

        if (pago.Offset <= 0)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                $"La recepcion INTERACTIVE_PAYMENT_CONFIRMATION tiene un Offset no valido ({pago.Offset}); debe ser mayor que cero.");
        }

        decimal importe = pago.Value / (decimal)pago.Offset;

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensajeConstante.ConfirmacionPago,
                ConstruirContenido(pago, importe),
                [],
                confirmacionPago: new DTOConfirmacionPagoMensaje
                {
                    Referencia = pago.ReferenceId,
                    IdentificadorPago = pago.PaymentId,
                    Estado = pago.Status,
                    Importe = importe,
                    Moneda = pago.Currency,
                    IdentificadorTransaccion = pago.TransactionId,
                    TipoTransaccion = pago.TransactionType
                }));
    }

    private static string ConstruirContenido(
        PaymentConfirmationMessageInfobip pago,
        decimal importe)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Pago {pago.Status} de {importe} {pago.Currency} (referencia {pago.ReferenceId})");
    }
}
