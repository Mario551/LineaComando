using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class CampoFormularioMensajeConfiguracion
    : IEntityTypeConfiguration<DAOCampoFormularioMensaje>
{
    public void Configure(EntityTypeBuilder<DAOCampoFormularioMensaje> builder)
    {
        builder.ToTable("per_campos_formulario_mensaje");
        builder.HasKey(campo => campo.ID)
            .HasName("per_pk_campos_formulario_mensaje");
        builder.Property(campo => campo.ID).HasColumnName("id");
        builder.Property(campo => campo.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(campo => campo.Orden).HasColumnName("orden");
        builder.Property(campo => campo.Ruta).HasColumnName("ruta").HasMaxLength(512);
        builder.Property(campo => campo.Valor).HasColumnName("valor");

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(campo => campo.IDMensaje)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_campos_formulario_mensaje_mensaje");

        builder.HasIndex(campo => new { campo.IDMensaje, campo.Orden })
            .IsUnique()
            .HasDatabaseName("per_uk_campos_formulario_mensaje_mensaje_orden");
    }
}
