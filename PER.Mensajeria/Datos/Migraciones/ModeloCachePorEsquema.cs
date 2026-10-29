using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// EF cachea el modelo por tipo de contexto; como el esquema forma parte del modelo,
/// debe formar parte de la clave para poder generar/aplicar varios esquemas en un proceso.
/// </summary>
public sealed class ModeloCachePorEsquema : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
    {
        return (
            context.GetType(),
            (context as IContextoConEsquema)?.Esquema,
            designTime);
    }
}
