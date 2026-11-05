using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class MensajeInteractivoConfiguracion
    : IEntityTypeConfiguration<DAOMensajeInteractivo>
{
    public void Configure(EntityTypeBuilder<DAOMensajeInteractivo> builder)
    {
        builder.ToTable("per_mensajes_interactivos");
        builder.HasKey(interactivo => interactivo.ID)
            .HasName("per_pk_mensajes_interactivos");
        builder.Property(interactivo => interactivo.ID).HasColumnName("id");
        builder.Property(interactivo => interactivo.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(interactivo => interactivo.Encabezado)
            .HasColumnName("encabezado")
            .HasMaxLength(60);
        builder.Property(interactivo => interactivo.Pie)
            .HasColumnName("pie")
            .HasMaxLength(60);
        builder.Property(interactivo => interactivo.TextoBoton)
            .HasColumnName("texto_boton")
            .HasMaxLength(20);

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(interactivo => interactivo.IDMensaje)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_mensajes_interactivos_mensaje");

        builder.HasIndex(interactivo => interactivo.IDMensaje)
            .IsUnique()
            .HasDatabaseName("per_uk_mensajes_interactivos_mensaje");
    }
}
