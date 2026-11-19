namespace PER.Comandos.LineaComandos.Cola.Procesadores
{
    public sealed class OpcionesProcesadorColaComandos
    {
        public TimeSpan PlazoAbandono { get; init; } = Almacen.PlazosColaComandos.LatidoProcesamiento;

        public TimeSpan IntervaloLatido { get; init; } = TimeSpan.FromMinutes(1);

        public TimeSpan LimiteIntentoGuardado { get; init; } = TimeSpan.FromSeconds(8);

        /// <summary>Con los valores por defecto el total queda por debajo de los 30 s de apagado del host.</summary>
        public int MaxIntentosGuardado { get; init; } = 3;

        /// <summary>Se duplica en cada reintento.</summary>
        public TimeSpan EsperaReintentoGuardado { get; init; } = TimeSpan.FromSeconds(1);

        public TimeSpan MargenComprobacionDiferida { get; init; } = TimeSpan.FromSeconds(1);
    }
}
