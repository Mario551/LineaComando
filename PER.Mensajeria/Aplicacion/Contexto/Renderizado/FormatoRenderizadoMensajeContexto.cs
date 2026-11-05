using System.Globalization;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado;

/// <summary>
/// Formatos compartidos por las estrategias de renderizado: importes con la
/// cultura es-CO y fechas cortas.
/// </summary>
public static class FormatoRenderizadoMensajeContexto
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-CO");

    /// <summary>
    /// Separa los miles con <c>.</c> y omite los decimales si el importe es
    /// entero; si no, usa dos decimales.
    /// </summary>
    public static string Importe(decimal importe)
    {
        string formato = importe == decimal.Truncate(importe)
            ? "#,0"
            : "#,0.00";
        return importe.ToString(formato, Cultura);
    }

    /// <summary>
    /// Fecha en formato <c>dd/MM HH:mm</c>.
    /// </summary>
    public static string Fecha(DateTime fecha)
    {
        return fecha.ToString("dd/MM HH:mm", Cultura);
    }
}
