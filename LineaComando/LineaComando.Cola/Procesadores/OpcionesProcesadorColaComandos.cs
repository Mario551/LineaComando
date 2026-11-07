namespace PER.Comandos.LineaComandos.Cola.Procesadores
{
    /// <summary>
    /// Opciones de tiempo y reintentos del <see cref="ProcesadorColaComandos"/>.
    /// </summary>
    public sealed class OpcionesProcesadorColaComandos
    {
        /// <summary>
        /// Plazo sin latido para considerar abandonado un comando en procesamiento.
        /// </summary>
        public TimeSpan PlazoAbandono { get; init; } = Almacen.PlazosColaComandos.LatidoProcesamiento;

        /// <summary>
        /// Cada cuánto se renueva el latido de los comandos en ejecución.
        /// </summary>
        public TimeSpan IntervaloLatido { get; init; } = TimeSpan.FromMinutes(1);

        /// <summary>
        /// Tiempo máximo de cada intento de guardar el resultado.
        /// </summary>
        public TimeSpan LimiteIntentoGuardado { get; init; } = TimeSpan.FromSeconds(8);

        /// <summary>
        /// Número de intentos para guardar el resultado. Con los valores por defecto
        /// (3 intentos de 8 s y esperas de 1 s y 2 s) el total queda por debajo de los
        /// 30 s de apagado por defecto del host.
        /// </summary>
        public int MaxIntentosGuardado { get; init; } = 3;

        /// <summary>
        /// Espera antes del segundo intento de guardado; se duplica en cada reintento.
        /// </summary>
        public TimeSpan EsperaReintentoGuardado { get; init; } = TimeSpan.FromSeconds(1);

        /// <summary>
        /// Margen añadido a la comprobación diferida de comandos abandonados.
        /// </summary>
        public TimeSpan MargenComprobacionDiferida { get; init; } = TimeSpan.FromSeconds(1);
    }
}
