using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Configuracion;

public class EstadoPreparacionArchivoConfiguracion
    : IEntityTypeConfiguration<DAOEstadoPreparacionArchivo>
{
    private readonly bool incluirDatos;

    public EstadoPreparacionArchivoConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOEstadoPreparacionArchivo> builder)
    {
        builder.ToTable("per_estados_preparacion_archivo");
        builder.HasKey(estado => estado.ID).HasName("per_pk_estados_preparacion_archivo");
        builder.Property(estado => estado.ID).HasColumnName("id").HasMaxLength(32);
        builder.Property(estado => estado.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOEstadoPreparacionArchivo { ID = "pendiente", Descripcion = "Pendiente" },
                new DAOEstadoPreparacionArchivo { ID = "preparado", Descripcion = "Preparado y almacenado" },
                new DAOEstadoPreparacionArchivo { ID = "en_memoria", Descripcion = "Descargado solo en memoria" },
                new DAOEstadoPreparacionArchivo { ID = "fallido", Descripcion = "Fallido" },
                new DAOEstadoPreparacionArchivo { ID = "no_requerido", Descripcion = "No requerido" });
        }
    }
}
