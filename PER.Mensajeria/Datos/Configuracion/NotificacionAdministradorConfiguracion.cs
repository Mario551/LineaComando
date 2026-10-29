using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class NotificacionAdministradorConfiguracion
    : IEntityTypeConfiguration<DAONotificacionAdministrador>
{
    public void Configure(EntityTypeBuilder<DAONotificacionAdministrador> builder)
    {
        builder.ToTable("per_notificaciones_administrador");
        builder.HasKey(notificacion => notificacion.ID);
        builder.Property(notificacion => notificacion.ID).HasColumnName("id");
        builder.Property(notificacion => notificacion.IDTipoNotificacionAdministrador)
            .HasColumnName("id_tipo_notificacion_administrador")
            .HasMaxLength(64);
        builder.Property(notificacion => notificacion.IDEstadoNotificacionAdministrador)
            .HasColumnName("id_estado_notificacion_administrador")
            .HasMaxLength(32);
        builder.Property(notificacion => notificacion.IDConversacion).HasColumnName("id_conversacion");
        builder.Property(notificacion => notificacion.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(notificacion => notificacion.Resumen).HasColumnName("resumen").HasMaxLength(500);
        builder.Property(notificacion => notificacion.Intentos).HasColumnName("intentos").HasDefaultValue(0);
        builder.Property(notificacion => notificacion.UltimoError).HasColumnName("ultimo_error");
        builder.Property(notificacion => notificacion.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .HasColumnType("timestamp without time zone")
            .HasDefaultValueSql("LOCALTIMESTAMP");
        builder.Property(notificacion => notificacion.FechaEnvio)
            .HasColumnName("fecha_envio")
            .HasColumnType("timestamp without time zone");

        builder.HasOne<DAOTipoNotificacionAdministrador>()
            .WithMany()
            .HasForeignKey(notificacion => notificacion.IDTipoNotificacionAdministrador)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_notificaciones_administrador_tipo");

        builder.HasOne<DAOEstadoNotificacionAdministrador>()
            .WithMany()
            .HasForeignKey(notificacion => notificacion.IDEstadoNotificacionAdministrador)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_notificaciones_administrador_estado");

        builder.HasOne<DAOConversacion>()
            .WithMany()
            .HasForeignKey(notificacion => notificacion.IDConversacion)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_notificaciones_administrador_conversacion");

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(notificacion => notificacion.IDMensaje)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_notificaciones_administrador_mensaje");

        builder.HasMany(notificacion => notificacion.Datos)
            .WithOne()
            .HasForeignKey(dato => dato.IDNotificacionAdministrador)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_datos_notificacion_administrador_notificacion");

        builder.HasIndex(notificacion => new
            {
                notificacion.IDEstadoNotificacionAdministrador,
                notificacion.FechaCreacion
            })
            .HasDatabaseName("ix_notificaciones_administrador_estado_fecha");
    }
}
