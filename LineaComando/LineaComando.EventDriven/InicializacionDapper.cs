using System.Runtime.CompilerServices;
using Dapper;

namespace PER.Comandos.LineaComandos.EventDriven
{
    /// <summary>
    /// Activa el mapeo de nombres de columna con guiones bajos al cargar el ensamblado.
    /// </summary>
    internal static class InicializacionDapper
    {
        [ModuleInitializer]
        internal static void Inicializar()
        {
            DefaultTypeMap.MatchNamesWithUnderscores = true;
        }
    }
}
