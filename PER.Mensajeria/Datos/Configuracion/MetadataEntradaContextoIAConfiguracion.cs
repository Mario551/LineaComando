using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Configuracion;

public class MetadataEntradaContextoIAConfiguracion : IEntityTypeConfiguration<DAOMetadataEntradaContextoIA>
{
    public void Configure(EntityTypeBuilder<DAOMetadataEntradaContextoIA> builder)
    {
        builder.ToTable("per_metadata_entradas_contexto_ia");
        builder.HasKey(entrada => entrada.ID);
        builder.Property(entrada => entrada.ID).HasColumnName("id");
        builder.Property(entrada => entrada.IDLineaConversacion).HasColumnName("id_linea_conversacion");
        builder.Property(entrada => entrada.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(entrada => entrada.IDProcesamientoInternoMensaje).HasColumnName("id_procesamiento_interno_mensaje");
        builder.Property(entrada => entrada.IDInformacionTecnicaLlamadaIA).HasColumnName("id_informacion_tecnica_llamada_ia");
        builder.Property(entrada => entrada.IDCompactacionContextoIncorporada).HasColumnName("id_compactacion_contexto_incorporada");
        builder.Property(entrada => entrada.IDArchivoMensaje).HasColumnName("id_archivo_mensaje");
        builder.Property(entrada => entrada.Orden).HasColumnName("orden");
        builder.Property(entrada => entrada.IDRolContextoIA).HasColumnName("id_rol_contexto_ia").HasMaxLength(32);
        builder.Property(entrada => entrada.IDTipoEntradaContextoIA).HasColumnName("id_tipo_entrada_contexto_ia").HasMaxLength(64);
        builder.Property(entrada => entrada.Contenido).HasColumnName("contenido");
        builder.Property(entrada => entrada.ToolCallID).HasColumnName("tool_call_id").HasMaxLength(128);
        builder.Property(entrada => entrada.FechaEntrada).HasColumnName("fecha_entrada").HasColumnType("timestamp without time zone");
        builder.Property(entrada => entrada.FechaCreacion).HasColumnName("fecha_creacion").HasColumnType("timestamp without time zone").HasDefaultValueSql("LOCALTIMESTAMP");

        builder.HasOne<DAOLineaConversacion>()
            .WithMany()
            .HasForeignKey(entrada => entrada.IDLineaConversacion)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_metadata_entradas_contexto_ia_linea");

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(entrada => entrada.IDMensaje)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_metadata_entradas_contexto_ia_mensaje");

        builder.HasOne<DAOProcesamientoInternoMensaje>()
            .WithMany()
            .HasForeignKey(entrada => entrada.IDProcesamientoInternoMensaje)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_metadata_entradas_contexto_ia_procesamiento");

        builder.HasOne<DAOInformacionTecnicaLlamadaIALineaConversacion>()
            .WithMany()
            .HasForeignKey(entrada => entrada.IDInformacionTecnicaLlamadaIA)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_metadata_entradas_contexto_ia_informacion");

        builder.HasOne<DAOCompactacionContextoConversacion>()
            .WithMany()
            .HasForeignKey(entrada => entrada.IDCompactacionContextoIncorporada)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_metadata_entradas_contexto_ia_compactacion");

        builder.HasOne<DAORolContextoIA>()
            .WithMany()
            .HasForeignKey(entrada => entrada.IDRolContextoIA)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_metadata_entradas_contexto_ia_rol");

        builder.HasOne<DAOTipoEntradaContextoIA>()
            .WithMany()
            .HasForeignKey(entrada => entrada.IDTipoEntradaContextoIA)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_metadata_entradas_contexto_ia_tipo");

        // Sin cascada: el archivo cuelga de per_mensajes igual que la entrada; con
        // cascada aqui se crearian rutas de borrado multiples en SQL Server.
        builder.HasOne<DAOArchivoMensaje>()
            .WithMany()
            .HasForeignKey(entrada => entrada.IDArchivoMensaje)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("per_fk_metadata_entradas_contexto_ia_archivo_mensaje");

        builder.HasIndex(entrada => new { entrada.IDLineaConversacion, entrada.Orden })
            .HasDatabaseName("ix_metadata_entradas_ia_linea_orden");
        builder.HasIndex(entrada => new { entrada.IDProcesamientoInternoMensaje, entrada.Orden })
            .HasDatabaseName("ix_metadata_entradas_ia_procesamiento_orden");
        builder.HasIndex(entrada => entrada.IDCompactacionContextoIncorporada)
            .HasDatabaseName("ix_metadata_entradas_ia_compactacion");
        builder.HasIndex(entrada => entrada.IDArchivoMensaje)
            .HasDatabaseName("per_ix_metadata_entradas_ia_archivo_mensaje");
    }
}
