using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Datos.Infobip.Configuracion;

/// <summary>SQL Server reserva key y action: se renombran esas columnas y sus apariciones en CHECK y filtros de índice.</summary>
internal static class NombresColumnasReservadasInfobip
{
    internal const string ColumnaKeySqlServer = "node_key";
    internal const string ColumnaActionSqlServer = "reaction_action";

    public static void Aplicar(ModelBuilder modelBuilder, bool esSqlServer)
    {
        if (!esSqlServer)
        {
            return;
        }

        RenombrarColumna<FlowResponseNodeInfobip>(
            modelBuilder,
            nameof(FlowResponseNodeInfobip.Key),
            ColumnaKeySqlServer);
        RenombrarColumna<ReactionMessageInfobip>(
            modelBuilder,
            nameof(ReactionMessageInfobip.Action),
            ColumnaActionSqlServer);
    }

    private static void RenombrarColumna<TEntidad>(
        ModelBuilder modelBuilder,
        string propiedad,
        string columnaSqlServer)
    {
        IMutableEntityType entidad = modelBuilder.Model.FindEntityType(typeof(TEntidad))
            ?? throw new InvalidOperationException(
                $"El modelo no contiene la entidad {typeof(TEntidad).FullName}.");
        IMutableProperty propiedadMapeada = entidad.FindProperty(propiedad)
            ?? throw new InvalidOperationException(
                $"La entidad {typeof(TEntidad).Name} no tiene la propiedad {propiedad}.");
        string columnaActual = propiedadMapeada.GetColumnName()
            ?? throw new InvalidOperationException(
                $"La propiedad {typeof(TEntidad).Name}.{propiedad} no tiene columna.");

        if (string.Equals(columnaActual, columnaSqlServer, StringComparison.Ordinal))
        {
            return;
        }

        foreach (IMutableCheckConstraint restriccion in entidad.GetCheckConstraints().ToList())
        {
            string sql = restriccion.Sql ?? string.Empty;
            string nuevoSql = ReemplazarIdentificador(sql, columnaActual, columnaSqlServer);

            string? nombre = restriccion.Name;

            if (nombre is not null && !string.Equals(sql, nuevoSql, StringComparison.Ordinal))
            {
                entidad.RemoveCheckConstraint(nombre);
                entidad.AddCheckConstraint(nombre, nuevoSql);
            }
        }

        foreach (IMutableIndex indice in entidad.GetIndexes().ToList())
        {
            string? filtro = indice.GetFilter();

            if (filtro is null)
            {
                continue;
            }

            indice.SetFilter(ReemplazarIdentificador(filtro, columnaActual, columnaSqlServer));
        }

        propiedadMapeada.SetColumnName(columnaSqlServer);
    }

    /// <summary>Solo como palabra completa, para no tocar otros nombres que lo contengan.</summary>
    private static string ReemplazarIdentificador(
        string texto,
        string identificadorActual,
        string identificadorNuevo)
    {
        return Regex.Replace(
            texto,
            $@"(?<![A-Za-z0-9_]){Regex.Escape(identificadorActual)}(?![A-Za-z0-9_])",
            identificadorNuevo,
            RegexOptions.CultureInvariant);
    }
}
