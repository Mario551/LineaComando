using System.Globalization;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

/// <summary>Los límites cuentan elementos de texto, no bytes.</summary>
internal static class TextoMensajeSaliente
{
    /// <summary>Un emoji o una letra con acentos combinados cuentan como un elemento.</summary>
    public static int ContarElementos(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        return new StringInfo(texto).LengthInTextElements;
    }

    /// <summary>OtherSymbol, pares sustitutos y los caracteres * _ ~ `.</summary>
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
