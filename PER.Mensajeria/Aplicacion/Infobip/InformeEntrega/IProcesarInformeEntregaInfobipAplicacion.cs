using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.Aplicacion.Infobip.InformeEntrega;

/// <summary>Los informes de una misma llamada se aplican en una única transacción.</summary>
public interface IProcesarInformeEntregaInfobipAplicacion
{
    Task<IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip>> EjecutarAsync(
        IReadOnlyList<DTOInfobipInformeEntrega> informes,
        CancellationToken cancellationToken);
}
