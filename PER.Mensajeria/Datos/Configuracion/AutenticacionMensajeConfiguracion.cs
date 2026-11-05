using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class AutenticacionMensajeConfiguracion
    : IEntityTypeConfiguration<DAOAutenticacionMensaje>
{
    public void Configure(EntityTypeBuilder<DAOAutenticacionMensaje> builder)
    {
        builder.ToTable("per_autenticaciones_mensaje");
        builder.HasKey(autenticacion => autenticacion.ID)
            .HasName("per_pk_autenticaciones_mensaje");
        builder.Property(autenticacion => autenticacion.ID).HasColumnName("id");
        builder.Property(autenticacion => autenticacion.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(autenticacion => autenticacion.Estado).HasColumnName("estado").HasMaxLength(64);
        builder.Property(autenticacion => autenticacion.HashPasskey)
            .HasColumnName("hash_passkey")
            .HasMaxLength(512);

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(autenticacion => autenticacion.IDMensaje)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_autenticaciones_mensaje_mensaje");

        builder.HasIndex(autenticacion => autenticacion.IDMensaje)
            .IsUnique()
            .HasDatabaseName("per_uk_autenticaciones_mensaje_mensaje");
    }
}
