using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.Aplicacion.Infobip.InformeEntrega;

/// <summary>
/// Procesa informes de entrega de Infobip. Los informes de una misma llamada se
/// guardan y aplican en una unica transaccion.
/// </summary>
public interface IProcesarInformeEntregaInfobipAplicacion
{
    Task<IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip>> EjecutarAsync(
        IReadOnlyList<DTOInfobipInformeEntrega> informes,
        CancellationToken cancellationToken);
}
