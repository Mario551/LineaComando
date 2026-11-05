using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class MensajeConfiguracion : IEntityTypeConfiguration<DAOMensaje>
{
    private readonly bool esSqlServer;

    public MensajeConfiguracion(bool esSqlServer)
    {
        this.esSqlServer = esSqlServer;
    }

    public void Configure(EntityTypeBuilder<DAOMensaje> builder)
    {
        builder.ToTable("per_mensajes");
        builder.HasKey(mensaje => mensaje.ID);
        builder.Property(mensaje => mensaje.ID).HasColumnName("id");
        builder.Property(mensaje => mensaje.IDLineaConversacion).HasColumnName("id_linea_conversacion");
        builder.Property(mensaje => mensaje.IDTipoMensaje).HasColumnName("id_tipo_mensaje").HasMaxLength(32);
        builder.Property(mensaje => mensaje.IDDireccionMensaje).HasColumnName("id_direccion_mensaje").HasMaxLength(32);
        builder.Property(mensaje => mensaje.TelefonoOrigen).HasColumnName("telefono_origen").HasMaxLength(64);
        builder.Property(mensaje => mensaje.TelefonoDestino).HasColumnName("telefono_destino").HasMaxLength(64);
        builder.Property(mensaje => mensaje.Contenido).HasColumnName("contenido");
        // El SQL existente en PostgreSQL define esta columna como TEXT; en SQL Server es NVARCHAR(128).
        PropertyBuilder<string?> identificadorExterno = builder
            .Property(mensaje => mensaje.IdentificadorExternoMensaje)
            .HasColumnName("identificador_externo_mensaje");
        if (esSqlServer)
        {
            identificadorExterno.HasMaxLength(128);
        }
        builder.Property(mensaje => mensaje.IDMensajeReferido).HasColumnName("id_mensaje_referido");
        builder.Property(mensaje => mensaje.IdentificadorExternoMensajeReferido)
            .HasColumnName("identificador_externo_mensaje_referido")
            .HasMaxLength(128);
        builder.Property(mensaje => mensaje.FechaMensaje).HasColumnName("fecha_mensaje").HasColumnType("timestamp without time zone");
        builder.Property(mensaje => mensaje.FechaCreacion).HasColumnName("fecha_creacion").HasColumnType("timestamp without time zone").HasDefaultValueSql("LOCALTIMESTAMP");
        builder.Property(mensaje => mensaje.FechaActualizacion).HasColumnName("fecha_actualizacion").HasColumnType("timestamp without time zone");

        builder.HasOne<DAOLineaConversacion>()
            .WithMany()
            .HasForeignKey(mensaje => mensaje.IDLineaConversacion)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_mensajes_linea_conversacion");

        builder.HasOne<DAOTipoMensaje>()
            .WithMany()
            .HasForeignKey(mensaje => mensaje.IDTipoMensaje)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_mensajes_tipo_mensaje");

        builder.HasOne<DAODireccionMensaje>()
            .WithMany()
            .HasForeignKey(mensaje => mensaje.IDDireccionMensaje)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_mensajes_direccion_mensaje");

        // Autorreferencia: SQL Server no admite cascada, asi que se restringe el borrado.
        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(mensaje => mensaje.IDMensajeReferido)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("per_fk_mensajes_mensaje_referido");

        builder.HasIndex(mensaje => mensaje.IDMensajeReferido)
            .HasDatabaseName("per_ix_mensajes_id_mensaje_referido");

        builder.HasIndex(mensaje => new { mensaje.IDLineaConversacion, mensaje.FechaCreacion, mensaje.ID })
            .HasDatabaseName("ix_mensajes_linea_fecha_id");
        builder.HasIndex(mensaje => new { mensaje.IDLineaConversacion, mensaje.IDDireccionMensaje, mensaje.IdentificadorExternoMensaje })
            .IsUnique()
            .HasFilter("identificador_externo_mensaje IS NOT NULL")
            .HasDatabaseName("ux_mensajes_idempotencia");
    }
}
