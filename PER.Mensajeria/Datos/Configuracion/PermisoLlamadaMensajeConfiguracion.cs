using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class PermisoLlamadaMensajeConfiguracion
    : IEntityTypeConfiguration<DAOPermisoLlamadaMensaje>
{
    public void Configure(EntityTypeBuilder<DAOPermisoLlamadaMensaje> builder)
    {
        builder.ToTable("per_permisos_llamada_mensaje");
        builder.HasKey(permiso => permiso.ID)
            .HasName("per_pk_permisos_llamada_mensaje");
        builder.Property(permiso => permiso.ID).HasColumnName("id");
        builder.Property(permiso => permiso.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(permiso => permiso.Respuesta).HasColumnName("respuesta").HasMaxLength(32);
        builder.Property(permiso => permiso.FechaExpiracion).HasColumnName("fecha_expiracion");

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(permiso => permiso.IDMensaje)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_permisos_llamada_mensaje_mensaje");

        builder.HasIndex(permiso => permiso.IDMensaje)
            .IsUnique()
            .HasDatabaseName("per_uk_permisos_llamada_mensaje_mensaje");
    }
}
