using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Cola.Colas;
using PER.Comandos.LineaComandos.Cola.Resultados;

namespace ComandosColaTest.Helpers
{
    /// <summary>
    /// Decorador de la cola en memoria que permite saber cuándo el procesador ya
    /// terminó la fase de arranque (carga de pendientes).
    /// </summary>
    public sealed class ColaComandosMemoriaObservable : IColaComandosMemoria
    {
        private readonly IColaComandosMemoria _interna;
        private readonly TaskCompletionSource _pendientesCargados =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ColaComandosMemoriaObservable(IColaComandosMemoria interna)
        {
            _interna = interna ?? throw new ArgumentNullException(nameof(interna));
        }

        public Task EsperarPendientesCargadosAsync() => _pendientesCargados.Task;

        public async Task CargarPendientesDesdeBaseDatosAsync(CancellationToken token = default)
        {
            await _interna.CargarPendientesDesdeBaseDatosAsync(token);
            _pendientesCargados.TrySetResult();
        }

        public Task<ComandoEncolado> EncolarAsync(
            SolicitudComando solicitud,
            CancellationToken token = default)
        {
            return _interna.EncolarAsync(solicitud, token);
        }

        public Task<ComandoEncolado> EsperarComandoAsync(
            long comandoId,
            CancellationToken token = default)
        {
            return _interna.EsperarComandoAsync(comandoId, token);
        }

        public IAsyncEnumerable<ComandoEnCola> LeerAsync(CancellationToken token = default)
        {
            return _interna.LeerAsync(token);
        }

        public void CompletarResultado(long comandoId, ResultadoComando resultado)
        {
            _interna.CompletarResultado(comandoId, resultado);
        }
    }
}
