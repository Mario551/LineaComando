using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>El esquema forma parte del modelo, así que va en la clave del caché.</summary>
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
