using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

internal static class InteractivoInfobipSalida
{
    private const string TipoEncabezadoTexto = "TEXT";

    public static DTOInfobipEncabezadoTexto? Encabezado(string? texto)
    {
        return string.IsNullOrWhiteSpace(texto)
            ? null
            : new DTOInfobipEncabezadoTexto
            {
                Type = TipoEncabezadoTexto,
                Text = texto
            };
    }

    public static DTOInfobipPieTexto? Pie(string? texto)
    {
        return string.IsNullOrWhiteSpace(texto)
            ? null
            : new DTOInfobipPieTexto { Text = texto };
    }
}
