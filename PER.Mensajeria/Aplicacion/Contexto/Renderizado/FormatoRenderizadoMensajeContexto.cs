using System.Globalization;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado;

/// <summary>Importes con la cultura es-CO y fechas cortas.</summary>
public static class FormatoRenderizadoMensajeContexto
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-CO");

    /// <summary>Sin decimales si el importe es entero; si no, dos.</summary>
    public static string Importe(decimal importe)
    {
        string formato = importe == decimal.Truncate(importe)
            ? "#,0"
            : "#,0.00";
        return importe.ToString(formato, Cultura);
    }

    public static string Fecha(DateTime fecha)
    {
        return fecha.ToString("dd/MM HH:mm", Cultura);
    }
}
