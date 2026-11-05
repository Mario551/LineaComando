using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

/// <summary>
/// Piezas comunes de los mensajes interactivos (botones y listas).
/// </summary>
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
