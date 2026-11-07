namespace PER.Comandos.LineaComandos.Cola.Almacen
{
    /// <summary>
    /// Plazos compartidos por el almacén de la cola de comandos.
    /// </summary>
    public static class PlazosColaComandos
    {
        /// <summary>
        /// Tiempo máximo que un comando puede estar en <c>procesando</c> sin renovar
        /// su latido antes de considerarse abandonado.
        /// </summary>
        public static readonly TimeSpan LatidoProcesamiento = TimeSpan.FromMinutes(5);
    }
}
