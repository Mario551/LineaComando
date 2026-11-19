using System.Runtime.CompilerServices;
using Dapper;

namespace PER.Comandos.LineaComandos.EventDriven
{
    internal static class InicializacionDapper
    {
        [ModuleInitializer]
        internal static void Inicializar()
        {
            DefaultTypeMap.MatchNamesWithUnderscores = true;
        }
    }
}
