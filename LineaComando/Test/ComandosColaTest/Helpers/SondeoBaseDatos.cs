namespace ComandosColaTest.Helpers
{
    /// <summary>
    /// Utilidades para esperar de forma activa a que la base de datos refleje
    /// un estado esperado, sin depender de un margen fijo de cancelación.
    /// </summary>
    internal static class SondeoBaseDatos
    {
        private static readonly TimeSpan TiempoMaximoEspera = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan IntervaloSondeo = TimeSpan.FromMilliseconds(50);

        /// <summary>
        /// Repite la condición hasta que se cumpla o se agote <see cref="TiempoMaximoEspera"/>.
        /// </summary>
        /// <param name="condicion">Comprobación que se ejecuta en cada sondeo.</param>
        /// <param name="descripcion">Descripción del estado esperado, usada en el error de timeout.</param>
        public static async Task EsperarHastaAsync(
            Func<Task<bool>> condicion,
            string descripcion)
        {
            DateTime limite = DateTime.UtcNow.Add(TiempoMaximoEspera);

            while (true)
            {
                if (await condicion())
                    return;

                if (DateTime.UtcNow >= limite)
                    throw new TimeoutException(
                        $"Se agotó el tiempo de espera ({TiempoMaximoEspera.TotalSeconds} s) esperando {descripcion}.");

                await Task.Delay(IntervaloSondeo);
            }
        }
    }
}
