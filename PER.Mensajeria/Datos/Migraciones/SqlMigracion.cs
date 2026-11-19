namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>El generador SQL de cada motor sustituye MarcadorEsquema por el esquema destino delimitado.</summary>
public static class SqlMigracion
{
    public const string MarcadorEsquema = "{ESQUEMA}";

    /// <summary>Un marcador sin punto posterior es un error de la migración y se rechaza.</summary>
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
