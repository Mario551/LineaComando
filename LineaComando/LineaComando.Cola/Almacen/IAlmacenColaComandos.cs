using PER.Comandos.LineaComandos.Cola.Resultados;

namespace PER.Comandos.LineaComandos.Cola.Almacen
{
    /// <summary>
    /// Acceso a cola de comandos.
    /// </summary>
    public interface IAlmacenColaComandos
    {
        /// <summary>
        /// Encola un nuevo comando.
        /// </summary>
        Task<long> EncolarAsync(ComandoEnCola comando, CancellationToken token = default);

        /// <summary>
        /// Obtiene comandos pendientes de procesar.
        /// </summary>
        Task<IEnumerable<ComandoEnCola>> ObtenerComandosPendientesAsync(int tamanioLote = 50, CancellationToken token = default);

        /// <summary>
        /// Marca comandos como procesando.
        /// </summary>
        Task<IEnumerable<ComandoEnCola>> MarcarComandosProcesandoAsync(long[] ids, CancellationToken token = default);

        /// <summary>
        /// Marca un comando como procesado con su resultado; éxito o error
        /// </summary>
        Task MarcarComoProcesadoAsync(long comandoId, ResultadoComando resultado, CancellationToken token = default);

        Task MarcarComoProcesadoAsync(
            long comandoId,
            ResultadoComando resultado,
            PayloadResultadoComando? payloadResultado,
            CancellationToken token = default);

        Task<ResultadoComandoPersistido?> ObtenerResultadoPersistidoAsync(
            long comandoId,
            CancellationToken token = default);

        /// <summary>
        /// Actualiza la fecha de lectura de los comandos especificados.
        /// </summary>
        Task ActualizarFechaLeidoAsync(long[] ids, CancellationToken token = default);

        /// <summary>
        /// Renueva el latido de procesamiento de los comandos indicados que sigan en
        /// estado <c>procesando</c>.
        /// </summary>
        Task RenovarLatidoProcesamientoAsync(long[] ids, CancellationToken token = default);

        /// <summary>
        /// Marca como <c>fallido</c> los comandos en <c>procesando</c> cuyo último
        /// latido (o fecha de lectura, si no tienen latido) supere el plazo indicado.
        /// </summary>
        /// <param name="plazo">
        /// Plazo sin latido para considerar un comando abandonado. Si es nulo se usa
        /// <see cref="PlazosColaComandos.LatidoProcesamiento"/>.
        /// </param>
        /// <param name="token">Token de cancelación.</param>
        /// <returns>Comandos marcados como fallidos.</returns>
        Task<IEnumerable<ComandoEnCola>> MarcarComandosAbandonadosComoFallidosAsync(
            TimeSpan? plazo = null,
            CancellationToken token = default);

        /// <summary>
        /// Obtiene el momento de vencimiento más próximo entre los comandos en
        /// <c>procesando</c> que aún no se consideran abandonados.
        /// </summary>
        /// <param name="plazo">
        /// Plazo sin latido para considerar un comando abandonado. Si es nulo se usa
        /// <see cref="PlazosColaComandos.LatidoProcesamiento"/>.
        /// </param>
        /// <param name="token">Token de cancelación.</param>
        /// <returns>El próximo vencimiento, o <c>null</c> si no hay comandos procesando.</returns>
        Task<DateTime?> ObtenerProximoVencimientoProcesamientoAsync(
            TimeSpan? plazo = null,
            CancellationToken token = default);

        /// <summary>
        /// Obtiene los milisegundos que faltan hasta el próximo vencimiento de
        /// procesamiento, calculados con el reloj del servidor de base de datos.
        /// </summary>
        /// <param name="plazo">
        /// Plazo sin latido para considerar un comando abandonado. Si es nulo se usa
        /// <see cref="PlazosColaComandos.LatidoProcesamiento"/>.
        /// </param>
        /// <param name="token">Token de cancelación.</param>
        /// <returns>Milisegundos restantes, o <c>null</c> si no hay comandos procesando.</returns>
        Task<long?> ObtenerMilisegundosHastaProximoVencimientoProcesamientoAsync(
            TimeSpan? plazo = null,
            CancellationToken token = default);
    }
}
