using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class DireccionContactoConfiguracion : IEntityTypeConfiguration<DAODireccionContacto>
{
    public void Configure(EntityTypeBuilder<DAODireccionContacto> builder)
    {
        builder.ToTable("per_direcciones_contactos");
        builder.HasKey(direccion => direccion.ID)
            .HasName("per_pk_direcciones_contactos");
        builder.Property(direccion => direccion.ID).HasColumnName("id");
        builder.Property(direccion => direccion.IDContacto).HasColumnName("id_contacto");
        builder.Property(direccion => direccion.Orden).HasColumnName("orden");
        builder.Property(direccion => direccion.Etiqueta).HasColumnName("etiqueta").HasMaxLength(64);
        builder.Property(direccion => direccion.Calle).HasColumnName("calle").HasMaxLength(512);
        builder.Property(direccion => direccion.Ciudad).HasColumnName("ciudad").HasMaxLength(256);
        builder.Property(direccion => direccion.DepartamentoEstado).HasColumnName("departamento_estado").HasMaxLength(256);
        builder.Property(direccion => direccion.CodigoPostal).HasColumnName("codigo_postal").HasMaxLength(32);
        builder.Property(direccion => direccion.Pais).HasColumnName("pais").HasMaxLength(128);
        builder.Property(direccion => direccion.CodigoPais).HasColumnName("codigo_pais").HasMaxLength(8);

        builder.HasIndex(direccion => new { direccion.IDContacto, direccion.Orden })
            .HasDatabaseName("per_ix_direcciones_contactos_contacto_orden");
    }
}
