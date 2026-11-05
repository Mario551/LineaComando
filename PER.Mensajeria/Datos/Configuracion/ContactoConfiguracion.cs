using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class ContactoConfiguracion : IEntityTypeConfiguration<DAOContacto>
{
    public void Configure(EntityTypeBuilder<DAOContacto> builder)
    {
        builder.ToTable("per_contactos");
        builder.HasKey(contacto => contacto.ID)
            .HasName("per_pk_contactos");
        builder.Property(contacto => contacto.ID).HasColumnName("id");
        builder.Property(contacto => contacto.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(contacto => contacto.Orden).HasColumnName("orden");
        builder.Property(contacto => contacto.NombreFormateado).HasColumnName("nombre_formateado").HasMaxLength(512);
        builder.Property(contacto => contacto.Nombres).HasColumnName("nombres").HasMaxLength(256);
        builder.Property(contacto => contacto.Apellidos).HasColumnName("apellidos").HasMaxLength(256);
        builder.Property(contacto => contacto.Organizacion).HasColumnName("organizacion").HasMaxLength(256);
        builder.Property(contacto => contacto.Departamento).HasColumnName("departamento").HasMaxLength(256);
        builder.Property(contacto => contacto.Cargo).HasColumnName("cargo").HasMaxLength(256);
        builder.Property(contacto => contacto.FechaNacimiento).HasColumnName("fecha_nacimiento");

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(contacto => contacto.IDMensaje)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_contactos_mensaje");

        builder.HasMany(contacto => contacto.Datos)
            .WithOne()
            .HasForeignKey(dato => dato.IDContacto)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_datos_contactos_contacto");

        builder.HasMany(contacto => contacto.Direcciones)
            .WithOne()
            .HasForeignKey(direccion => direccion.IDContacto)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_direcciones_contactos_contacto");

        builder.HasIndex(contacto => new { contacto.IDMensaje, contacto.Orden })
            .IsUnique()
            .HasDatabaseName("per_uk_contactos_mensaje_orden");
    }
}
