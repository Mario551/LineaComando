using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Datos.Infobip.Configuracion;

/// <summary>
/// SQL Server reserva las palabras "key" y "action", que se usan como nombre de columna
/// en dos tablas de Infobip. En ese motor las columnas se llaman distinto y tambien hay
/// que reescribir las restricciones de comprobacion y los filtros de indice, que se
/// escriben como texto SQL literal y EF copia tal cual a la migracion.
/// En PostgreSQL el modelo no cambia.
///
/// Lo aplican los dos contextos que conocen el motor (la aplicacion y el de migraciones)
/// despues de registrar las configuraciones, de modo que el nombre solo se decide aqui.
/// </summary>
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

    /// <summary>
    /// Cambia el nombre de la columna y sustituye sus apariciones como identificador en
    /// las restricciones de comprobacion y en los filtros de indice de la entidad.
    /// </summary>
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

    /// <summary>
    /// Sustituye el identificador solo cuando aparece como palabra completa, para no
    /// tocar nombres de restricciones ni de otras columnas que lo contengan.
    /// </summary>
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
