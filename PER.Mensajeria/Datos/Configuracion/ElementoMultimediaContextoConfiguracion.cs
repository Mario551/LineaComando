using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Configuracion;

public class ElementoMultimediaContextoConfiguracion
    : IEntityTypeConfiguration<DAOElementoMultimediaContexto>
{
    public void Configure(EntityTypeBuilder<DAOElementoMultimediaContexto> builder)
    {
        builder.ToTable("per_elementos_multimedia_contexto");
        builder.HasKey(elemento => elemento.ID)
            .HasName("per_pk_elementos_multimedia_contexto");
        builder.Property(elemento => elemento.ID)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();
        builder.Property(elemento => elemento.IDMetadataEntradaContextoIA)
            .HasColumnName("id_metadata_entrada_contexto_ia")
            .IsRequired();
        builder.Property(elemento => elemento.Orden)
            .HasColumnName("orden")
            .IsRequired();
        builder.Property(elemento => elemento.Identificador)
            .HasColumnName("identificador")
            .HasMaxLength(128)
            .IsRequired();
        builder.Property(elemento => elemento.TipoMensaje)
            .HasColumnName("tipo_mensaje")
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(elemento => elemento.Mime)
            .HasColumnName("mime")
            .HasMaxLength(128)
            .IsRequired();
        builder.Property(elemento => elemento.Extension)
            .HasColumnName("extension")
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(elemento => elemento.Proveedor)
            .HasColumnName("proveedor")
            .HasMaxLength(64)
            .IsRequired();
        builder.Property(elemento => elemento.Clave)
            .HasColumnName("clave")
            .HasMaxLength(1024)
            .IsRequired();
        builder.Property(elemento => elemento.NombreArchivo)
            .HasColumnName("nombre_archivo")
            .HasMaxLength(512);
        builder.Property(elemento => elemento.TamanoBytes)
            .HasColumnName("tamano_bytes");
        builder.Property(elemento => elemento.Pie)
            .HasColumnName("pie")
            .HasMaxLength(1024);
        builder.Property(elemento => elemento.VigenteHasta)
            .HasColumnName("vigente_hasta")
            .HasColumnType("timestamp without time zone");

        builder.HasOne<DAOMetadataEntradaContextoIA>()
            .WithMany()
            .HasForeignKey(elemento => elemento.IDMetadataEntradaContextoIA)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("per_fk_elementos_multimedia_contexto_metadata_entrada");

        builder.HasIndex(elemento => new { elemento.IDMetadataEntradaContextoIA, elemento.Identificador })
            .IsUnique()
            .HasDatabaseName("per_uk_elementos_multimedia_contexto_entrada_identificador");

        builder.HasIndex(elemento => new { elemento.IDMetadataEntradaContextoIA, elemento.Orden })
            .HasDatabaseName("per_ix_elementos_multimedia_contexto_entrada_orden");
    }
}
