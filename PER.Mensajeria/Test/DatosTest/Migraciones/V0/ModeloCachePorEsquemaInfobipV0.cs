using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace DatosTest.Migraciones.V0;

/// <summary>
/// EF cachea el modelo por tipo de contexto; el esquema forma parte del modelo,
/// por lo que debe formar parte de la clave para inicializar varios esquemas en un proceso.
/// </summary>
internal sealed class ModeloCachePorEsquemaInfobipV0 : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
    {
        return context is ContextoInfobipInicializacionDBV0 contexto
            ? (context.GetType(), contexto.Esquema, designTime)
            : (context.GetType(), designTime);
    }
}
