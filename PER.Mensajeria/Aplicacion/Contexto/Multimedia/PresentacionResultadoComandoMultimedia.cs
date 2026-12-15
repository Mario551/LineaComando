using System.Globalization;
using PER.Mensajeria.Core.Multimedia;

namespace PER.Mensajeria.Aplicacion.Contexto.Multimedia;

/// <summary>La IA solo recibe el identificador y los datos para elegir, sin referencias ni URLs.</summary>
public static class PresentacionResultadoComandoMultimedia
{
    public static string Formatear(ResultadoMultimediaComando resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);

        List<string> lineas = [];

        if (!string.IsNullOrWhiteSpace(resultado.Texto))
        {
            lineas.Add(resultado.Texto);
        }

        foreach (ElementoMultimedia elemento in resultado.Elementos)
        {
            lineas.Add(DescribirElemento(elemento));
        }

        if (resultado.VigenteHasta.HasValue)
        {
            lineas.Add(
                "Vigente hasta: "
                + resultado.VigenteHasta.Value.ToString("O", CultureInfo.InvariantCulture));
        }

        if (lineas.Count == 0)
        {
            return "Sin elementos multimedia disponibles.";
        }

        return string.Join('\n', lineas);
    }

    private static string DescribirElemento(ElementoMultimedia elemento)
    {
        string descripcion =
            $"[{elemento.Identificador}] {elemento.TipoContenido.TipoMensaje} ({elemento.TipoContenido.Extension})";

        if (!string.IsNullOrWhiteSpace(elemento.Descripcion))
        {
            descripcion += " · " + elemento.Descripcion;
        }

        if (!string.IsNullOrWhiteSpace(elemento.Pie))
        {
            descripcion += " · Pie: «" + elemento.Pie + "»";
        }

        return descripcion;
    }
}
