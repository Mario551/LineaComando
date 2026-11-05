using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Datos.Infobip.Configuracion;

internal sealed class InformeEntregaInfobipConfiguracion :
    IEntityTypeConfiguration<DAOInformeEntregaInfobip>
{
    public void Configure(EntityTypeBuilder<DAOInformeEntregaInfobip> builder)
    {
        builder.ToTable("per_informes_entrega_infobip");
        builder.HasKey(informe => informe.ID)
            .HasName("per_pk_informes_entrega_infobip");

        builder.Property(informe => informe.ID)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();
        builder.Property(informe => informe.MessageIDInfobip)
            .HasColumnName("message_id_infobip")
            .HasMaxLength(128)
            .IsRequired();
        builder.Property(informe => informe.IDIntentoEnvioMensajeInfobip)
            .HasColumnName("id_intento_envio_mensaje_infobip");
        builder.Property(informe => informe.IDEstadoInfobip)
            .HasColumnName("id_estado_infobip")
            .IsRequired();
        builder.Property(informe => informe.EstadoInfobip)
            .HasColumnName("estado_infobip")
            .HasMaxLength(128)
            .IsRequired();
        builder.Property(informe => informe.IDGrupoEstadoInfobip)
            .HasColumnName("id_grupo_estado_infobip")
            .IsRequired();
        builder.Property(informe => informe.GrupoEstadoInfobip)
            .HasColumnName("grupo_estado_infobip")
            .HasMaxLength(64)
            .IsRequired();
        builder.Property(informe => informe.DescripcionEstadoInfobip)
            .HasColumnName("descripcion_estado_infobip");
        builder.Property(informe => informe.IDErrorInfobip)
            .HasColumnName("id_error_infobip");
        builder.Property(informe => informe.ErrorInfobip)
            .HasColumnName("error_infobip")
            .HasMaxLength(128);
        builder.Property(informe => informe.DescripcionErrorInfobip)
            .HasColumnName("descripcion_error_infobip");
        builder.Property(informe => informe.GrupoErrorInfobip)
            .HasColumnName("grupo_error_infobip")
            .HasMaxLength(64);
        builder.Property(informe => informe.ErrorPermanente)
            .HasColumnName("error_permanente");
        builder.Property(informe => informe.EnviadoEn)
            .HasColumnName("enviado_en");
        builder.Property(informe => informe.FinalizadoEn)
            .HasColumnName("finalizado_en");
        builder.Property(informe => informe.CallbackData)
            .HasColumnName("callback_data");
        builder.Property(informe => informe.Destinatario)
            .HasColumnName("destinatario")
            .HasMaxLength(64);
        builder.Property(informe => informe.Canal)
            .HasColumnName("canal")
            .HasMaxLength(32);
        builder.Property(informe => informe.FechaRecepcion)
            .HasColumnName("fecha_recepcion")
            .IsRequired();

        builder.HasOne<DAOIntentoEnvioMensajeInfobip>()
            .WithMany()
            .HasForeignKey(informe => informe.IDIntentoEnvioMensajeInfobip)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("per_fk_informes_entrega_infobip_intento");

        builder.HasIndex(informe => informe.MessageIDInfobip)
            .HasDatabaseName("per_ix_informes_entrega_infobip_message");
        builder.HasIndex(informe => new
            {
                informe.MessageIDInfobip,
                informe.IDEstadoInfobip
            })
            .IsUnique()
            .HasDatabaseName("per_uk_informes_entrega_infobip_message_estado");
    }
}
