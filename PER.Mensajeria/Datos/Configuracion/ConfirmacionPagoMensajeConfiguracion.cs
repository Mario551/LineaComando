using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class ConfirmacionPagoMensajeConfiguracion
    : IEntityTypeConfiguration<DAOConfirmacionPagoMensaje>
{
    public void Configure(EntityTypeBuilder<DAOConfirmacionPagoMensaje> builder)
    {
        builder.ToTable("per_confirmaciones_pago_mensaje");
        builder.HasKey(confirmacion => confirmacion.ID)
            .HasName("per_pk_confirmaciones_pago_mensaje");
        builder.Property(confirmacion => confirmacion.ID).HasColumnName("id");
        builder.Property(confirmacion => confirmacion.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(confirmacion => confirmacion.Referencia).HasColumnName("referencia").HasMaxLength(128);
        builder.Property(confirmacion => confirmacion.IdentificadorPago)
            .HasColumnName("identificador_pago")
            .HasMaxLength(128);
        builder.Property(confirmacion => confirmacion.Estado).HasColumnName("estado").HasMaxLength(64);
        builder.Property(confirmacion => confirmacion.Importe)
            .HasColumnName("importe")
            .HasPrecision(18, 4);
        builder.Property(confirmacion => confirmacion.Moneda).HasColumnName("moneda").HasMaxLength(3);
        builder.Property(confirmacion => confirmacion.IdentificadorTransaccion)
            .HasColumnName("identificador_transaccion")
            .HasMaxLength(128);
        builder.Property(confirmacion => confirmacion.TipoTransaccion)
            .HasColumnName("tipo_transaccion")
            .HasMaxLength(64);

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(confirmacion => confirmacion.IDMensaje)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_confirmaciones_pago_mensaje_mensaje");

        builder.HasIndex(confirmacion => confirmacion.IDMensaje)
            .IsUnique()
            .HasDatabaseName("per_uk_confirmaciones_pago_mensaje_mensaje");
    }
}
