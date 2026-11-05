using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class RespuestaInteractivaMensajeConfiguracion
    : IEntityTypeConfiguration<DAORespuestaInteractivaMensaje>
{
    public void Configure(EntityTypeBuilder<DAORespuestaInteractivaMensaje> builder)
    {
        builder.ToTable("per_respuestas_interactivas_mensaje");
        builder.HasKey(respuesta => respuesta.ID)
            .HasName("per_pk_respuestas_interactivas_mensaje");
        builder.Property(respuesta => respuesta.ID).HasColumnName("id");
        builder.Property(respuesta => respuesta.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(respuesta => respuesta.IdentificadorOpcion)
            .HasColumnName("identificador_opcion")
            .HasMaxLength(256);
        builder.Property(respuesta => respuesta.TituloOpcion).HasColumnName("titulo_opcion").HasMaxLength(256);
        builder.Property(respuesta => respuesta.DescripcionOpcion)
            .HasColumnName("descripcion_opcion")
            .HasMaxLength(512);

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(respuesta => respuesta.IDMensaje)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_respuestas_interactivas_mensaje_mensaje");

        builder.HasIndex(respuesta => respuesta.IDMensaje)
            .IsUnique()
            .HasDatabaseName("per_uk_respuestas_interactivas_mensaje_mensaje");
    }
}
