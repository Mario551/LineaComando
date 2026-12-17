using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PER.Mensajeria.Entidad.Catalogos;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Configuracion;

public class RolContextoIAConfiguracion : IEntityTypeConfiguration<DAORolContextoIA>
{
    private readonly bool incluirDatos;

    public RolContextoIAConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAORolContextoIA> builder)
    {
        builder.ToTable("per_roles_contexto_ia");
        builder.HasKey(rol => rol.ID);
        builder.Property(rol => rol.ID).HasColumnName("id").HasMaxLength(32);
        builder.Property(rol => rol.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAORolContextoIA { ID = RolContextoIAConstante.Sistema, Descripcion = "Sistema" },
                new DAORolContextoIA { ID = RolContextoIAConstante.Usuario, Descripcion = "Usuario" },
                new DAORolContextoIA { ID = RolContextoIAConstante.Asistente, Descripcion = "Asistente" },
                new DAORolContextoIA { ID = RolContextoIAConstante.Herramienta, Descripcion = "Herramienta" });
        }
    }
}
