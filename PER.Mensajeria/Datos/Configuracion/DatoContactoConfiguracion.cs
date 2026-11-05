using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class DatoContactoConfiguracion : IEntityTypeConfiguration<DAODatoContacto>
{
    public void Configure(EntityTypeBuilder<DAODatoContacto> builder)
    {
        builder.ToTable("per_datos_contactos");
        builder.HasKey(dato => dato.ID)
            .HasName("per_pk_datos_contactos");
        builder.Property(dato => dato.ID).HasColumnName("id");
        builder.Property(dato => dato.IDContacto).HasColumnName("id_contacto");
        builder.Property(dato => dato.IDTipoDatoContacto).HasColumnName("id_tipo_dato_contacto").HasMaxLength(32);
        builder.Property(dato => dato.Orden).HasColumnName("orden");
        builder.Property(dato => dato.Etiqueta).HasColumnName("etiqueta").HasMaxLength(64);
        builder.Property(dato => dato.Valor).HasColumnName("valor").HasMaxLength(512);
        builder.Property(dato => dato.IdentificadorWhatsapp).HasColumnName("identificador_whatsapp").HasMaxLength(64);

        builder.HasOne<DAOTipoDatoContacto>()
            .WithMany()
            .HasForeignKey(dato => dato.IDTipoDatoContacto)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("per_fk_datos_contactos_tipo_dato_contacto");

        builder.HasIndex(dato => new { dato.IDContacto, dato.IDTipoDatoContacto, dato.Orden })
            .IsUnique()
            .HasDatabaseName("per_uk_datos_contactos_contacto_tipo_orden");
    }
}
