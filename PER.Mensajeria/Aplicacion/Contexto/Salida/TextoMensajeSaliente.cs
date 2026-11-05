using System.Globalization;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

/// <summary>
/// Utilidades de texto compartidas por las estrategias de lectura: los limites
/// cuentan elementos de texto (no bytes) y los titulos no admiten emojis ni
/// marcas de markdown.
/// </summary>
internal static class TextoMensajeSaliente
{
    /// <summary>
    /// Cuenta caracteres de texto: una letra con acentos combinados o un emoji
    /// fuera del plano basico cuentan como un solo elemento.
    /// </summary>
    public static int ContarElementos(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        return new StringInfo(texto).LengthInTextElements;
    }

    /// <summary>
    /// Rechaza caracteres de categoria Unicode <c>OtherSymbol</c>, pares
    /// sustitutos (emojis fuera del plano basico) y los caracteres de markdown
    /// <c>*</c>, <c>_</c>, <c>~</c> y <c>`</c>.
    /// </summary>
    public static bool TieneEmojiOMarkdown(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);

        for (int indice = 0; indice < texto.Length; indice++)
        {
            char caracter = texto[indice];
            if (char.IsSurrogate(caracter)
                || caracter is '*' or '_' or '~' or '`'
                || CharUnicodeInfo.GetUnicodeCategory(caracter)
                    == UnicodeCategory.OtherSymbol)
            {
                return true;
            }
        }

        return false;
    }

    public static bool TieneEspaciosAlInicioOFin(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        return !string.Equals(texto, texto.Trim(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Agrega un error si el valor obligatorio esta vacio o supera el limite.
    /// </summary>
    public static void ValidarObligatorio(
        string? valor,
        string campo,
        int minimo,
        int maximo,
        List<string> errores)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            errores.Add($"El campo '{campo}' es obligatorio.");
            return;
        }

        int longitud = ContarElementos(valor);
        if (longitud < minimo || longitud > maximo)
        {
            errores.Add(
                $"El campo '{campo}' debe tener entre {minimo} y {maximo} caracteres; "
                + $"tiene {longitud}.");
        }
    }

    /// <summary>
    /// Agrega un error si el valor opcional esta presente y supera el limite.
    /// </summary>
    public static void ValidarOpcional(
        string? valor,
        string campo,
        int maximo,
        List<string> errores)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return;
        }

        int longitud = ContarElementos(valor);
        if (longitud > maximo)
        {
            errores.Add(
                $"El campo '{campo}' no puede superar {maximo} caracteres; "
                + $"tiene {longitud}.");
        }
    }
}
