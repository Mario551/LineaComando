namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Convenciones del SQL literal que usan las migraciones de datos. El marcador de
/// esquema lo sustituye el generador SQL de cada motor por el esquema destino
/// delimitado, porque las migraciones se generan sin esquema y el destino se decide
/// al aplicarlas. Sin esquema destino las tablas quedan sin calificar y usan el
/// esquema por defecto de la conexion.
/// </summary>
public static class SqlMigracion
{
    /// <summary>Marcador que precede al nombre de la tabla: <c>{ESQUEMA}.tabla</c>.</summary>
    public const string MarcadorEsquema = "{ESQUEMA}";

    /// <summary>
    /// Sustituye el marcador en el SQL de la migracion. Con esquema destino deja
    /// <c>"esquema".tabla</c>; sin esquema deja <c>tabla</c>. Un marcador sin el punto
    /// posterior es un error de la migracion: se rechaza para que nunca llegue a la
    /// base de datos.
    /// </summary>
    public static string ResolverMarcadorEsquema(string sql, string? esquemaDelimitado)
    {
        string prefijo = MarcadorEsquema + ".";
        string reemplazo = string.IsNullOrWhiteSpace(esquemaDelimitado)
            ? string.Empty
            : esquemaDelimitado + ".";

        string resultado = sql.Replace(prefijo, reemplazo, StringComparison.Ordinal);

        if (resultado.Contains(MarcadorEsquema, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"El SQL de la migracion usa {MarcadorEsquema} sin el punto que lo une a la tabla.");
        }

        return resultado;
    }
}
