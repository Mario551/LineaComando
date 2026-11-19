namespace PER.Comandos.LineaComandos.Cola.Almacen
{
    public static class PlazosColaComandos
    {
        /// <summary>Tiempo en procesando sin renovar el latido antes de considerarse abandonado.</summary>
        public static readonly TimeSpan LatidoProcesamiento = TimeSpan.FromMinutes(5);
    }
}
