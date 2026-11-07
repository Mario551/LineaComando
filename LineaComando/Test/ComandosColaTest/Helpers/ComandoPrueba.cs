using Microsoft.Extensions.Logging;
using PER.Comandos.LineaComandos.Atributo;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Comando;

namespace ComandosColaTest.Helpers
{
    /// <summary>
    /// Comando de prueba que simula procesamiento y escribe resultado.
    /// </summary>
    public class ComandoPrueba : ComandoBase<string, ResultadoComando>
    {
        private ILogger? _logger;
        private string _mensaje = "Comando ejecutado correctamente";
        private bool _deberiaFallar = false;
        private int _tiempoEjecucionMs = 0;
        private int _ejecuciones;

        /// <summary>Número de veces que se ha ejecutado esta instancia concreta.</summary>
        public int Ejecuciones => Volatile.Read(ref _ejecuciones);

        public ComandoPrueba(ILogger? logger = null)
        {
            _logger = logger;
        }

        public ComandoPrueba(string mensaje, bool deberiaFallar = false, int tiempoEjecucionMs = 0, ILogger? logger = null)
        {
            _mensaje = mensaje;
            _deberiaFallar = deberiaFallar;
            _tiempoEjecucionMs = tiempoEjecucionMs;
            _logger = logger;
        }

        public override void Preparar(ICollection<Parametro> parametros)
        {
            var paramMensaje = parametros.FirstOrDefault(p => p.Nombre == "--mensaje");
            if (paramMensaje != null)
            {
                _mensaje = paramMensaje.Valor?.ToString() ?? _mensaje;
            }

            var paramFallar = parametros.FirstOrDefault(p => p.Nombre == "--fallar");
            if (paramFallar != null)
            {
                _deberiaFallar = paramFallar.Valor?.ToString()?.ToLower() == "true";
            }
        }

        public override async Task<ResultadoComando> EjecutarAsync(string entrada, CancellationToken token = default)
        {
            await EmpezarAsync(token);

            try
            {
                Interlocked.Increment(ref _ejecuciones);
                _logger?.LogInformation("Ejecutando comando de prueba: {Mensaje}", _mensaje);

                if (_tiempoEjecucionMs > 0)
                {
                    await Task.Delay(_tiempoEjecucionMs, token);
                }

                if (_deberiaFallar)
                {
                    return ResultadoComando.Fallo("Error simulado en comando de prueba");
                }

                return ResultadoComando.Exito(_mensaje);
            }
            finally
            {
                await FinalizarAsync(token);
            }
        }
    }

    /// <summary>
    /// Comando de prueba que señala cuándo ha terminado su trabajo y espera una
    /// liberación externa antes de devolver el resultado.
    /// </summary>
    public class ComandoPruebaConSenal : ComandoBase<string, ResultadoComando>
    {
        private readonly TaskCompletionSource _ejecutado =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _continuar =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _ejecuciones;

        /// <summary>Número de veces que se ha ejecutado esta instancia concreta.</summary>
        public int Ejecuciones => Volatile.Read(ref _ejecuciones);

        /// <summary>Se completa cuando el comando ha realizado su trabajo.</summary>
        public Task EsperarEjecutadoAsync() => _ejecutado.Task;

        /// <summary>Permite que el comando devuelva su resultado.</summary>
        public void Continuar() => _continuar.TrySetResult();

        public override void Preparar(ICollection<Parametro> parametros)
        {
        }

        public override async Task<ResultadoComando> EjecutarAsync(
            string entrada,
            CancellationToken token = default)
        {
            Interlocked.Increment(ref _ejecuciones);
            _ejecutado.TrySetResult();
            await _continuar.Task;
            return ResultadoComando.Exito("comando con señal ejecutado");
        }
    }

    /// <summary>
    /// Comando de suma para pruebas con parámetros.
    /// </summary>
    public class ComandoSuma : ComandoBase<string, ResultadoComando>
    {
        private int _a;
        private int _b;

        public override void Preparar(ICollection<Parametro> parametros)
        {
            var paramA = parametros.FirstOrDefault(p => p.Nombre == "--a");
            var paramB = parametros.FirstOrDefault(p => p.Nombre == "--b");

            _a = int.Parse(paramA?.Valor?.ToString() ?? "0");
            _b = int.Parse(paramB?.Valor?.ToString() ?? "0");
        }

        public override async Task<ResultadoComando> EjecutarAsync(string entrada, CancellationToken token = default)
        {
            await EmpezarAsync(token);

            try
            {
                int resultado = _a + _b;
                return ResultadoComando.Exito($"Resultado: {resultado}");
            }
            finally
            {
                await FinalizarAsync(token);
            }
        }
    }
}
