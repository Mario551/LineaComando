using System.Globalization;

namespace PER.Comandos.LineaComandos.Atributo
{
    /// <summary>Tiene prioridad sobre el tiempo máximo global de la cola; formato "hh:mm:ss".</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true)]
    public sealed class TiempoMaximoEjecucionAttribute : Attribute
    {
        public TiempoMaximoEjecucionAttribute(string tiempoMaximo)
        {
            TimeSpan valor = TimeSpan.Parse(tiempoMaximo, CultureInfo.InvariantCulture);
            if (valor <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(tiempoMaximo), "El tiempo máximo de ejecución debe ser mayor a cero.");

            TiempoMaximo = valor;
        }

        public TimeSpan TiempoMaximo { get; }
    }
}
