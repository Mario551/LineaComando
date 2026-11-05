using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class OpcionMensajeConfiguracion
    : IEntityTypeConfiguration<DAOOpcionMensaje>
{
    public void Configure(EntityTypeBuilder<DAOOpcionMensaje> builder)
    {
        builder.ToTable("per_opciones_mensaje");
        builder.HasKey(opcion => opcion.ID)
            .HasName("per_pk_opciones_mensaje");
        builder.Property(opcion => opcion.ID).HasColumnName("id");
        builder.Property(opcion => opcion.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(opcion => opcion.Orden).HasColumnName("orden");
        builder.Property(opcion => opcion.Seccion)
            .HasColumnName("seccion")
            .HasMaxLength(24);
        builder.Property(opcion => opcion.Identificador)
            .HasColumnName("identificador")
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(opcion => opcion.Titulo)
            .HasColumnName("titulo")
            .HasMaxLength(24)
            .IsRequired();
        builder.Property(opcion => opcion.Descripcion)
            .HasColumnName("descripcion")
            .HasMaxLength(72);

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(opcion => opcion.IDMensaje)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_opciones_mensaje_mensaje");

        builder.HasIndex(opcion => new { opcion.IDMensaje, opcion.Identificador })
            .IsUnique()
            .HasDatabaseName("per_uk_opciones_mensaje_mensaje_identificador");

        builder.HasIndex(opcion => new { opcion.IDMensaje, opcion.Orden })
            .HasDatabaseName("per_ix_opciones_mensaje_mensaje_orden");
    }
}
