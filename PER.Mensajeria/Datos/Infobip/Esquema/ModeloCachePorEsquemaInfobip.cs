using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace PER.Mensajeria.Datos.Infobip.Esquema;

/// <summary>
/// EF cachea el modelo por tipo de contexto; el esquema forma parte del modelo,
/// por lo que debe formar parte de la clave para inicializar varios esquemas en un proceso.
/// </summary>
internal sealed class ModeloCachePorEsquemaInfobip : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
    {
        return context is ContextoInfobipInicializacionDB contexto
            ? (context.GetType(), contexto.Esquema, designTime)
            : (context.GetType(), designTime);
    }
}
