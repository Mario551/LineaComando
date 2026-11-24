namespace PER.Comandos.LineaComandos.Cola.Procesadores
{
    public sealed class OpcionesProcesadorColaComandos
    {
        public TimeSpan IntervaloLatido { get; init; } = TimeSpan.FromMinutes(1);

        /// <summary>Null: sin límite. Un [TiempoMaximoEjecucion] en el comando tiene prioridad.</summary>
        public TimeSpan? TiempoMaximoEjecucion { get; init; }

        /// <summary>Espera tras cancelar por tiempo máximo antes de dar el comando por fallido sin que haya respondido.</summary>
        public TimeSpan MargenCancelacion { get; init; } = TimeSpan.FromSeconds(30);

        public TimeSpan LimiteIntentoGuardado { get; init; } = TimeSpan.FromSeconds(8);

        /// <summary>Con los valores por defecto el total queda por debajo de los 30 s de apagado del host.</summary>
        public int MaxIntentosGuardado { get; init; } = 3;

        /// <summary>Se duplica en cada reintento.</summary>
        public TimeSpan EsperaReintentoGuardado { get; init; } = TimeSpan.FromSeconds(1);
    }
}
