using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class DireccionMensajeConfiguracion : IEntityTypeConfiguration<DAODireccionMensaje>
{
    private readonly bool incluirDatos;

    public DireccionMensajeConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAODireccionMensaje> builder)
    {
        builder.ToTable("per_direcciones_mensaje");
        builder.HasKey(direccionMensaje => direccionMensaje.ID);
        builder.Property(direccionMensaje => direccionMensaje.ID).HasColumnName("id").HasMaxLength(32);
        builder.Property(direccionMensaje => direccionMensaje.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAODireccionMensaje { ID = "entrada", Descripcion = "Entrada" },
                new DAODireccionMensaje { ID = "salida", Descripcion = "Salida" });
        }
    }
}
