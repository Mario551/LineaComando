using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class ArchivoMensajeConfiguracion : IEntityTypeConfiguration<DAOArchivoMensaje>
{
    // Debe coincidir con EstadoPreparacionArchivoConstante.NoRequerido; el proyecto
    // Datos no referencia Core, por eso el valor se repite aqui.
    private const string EstadoPreparacionNoRequerido = "no_requerido";

    public void Configure(EntityTypeBuilder<DAOArchivoMensaje> builder)
    {
        builder.ToTable("per_archivos_mensaje");
        builder.HasKey(archivoMensaje => archivoMensaje.ID);
        builder.Property(archivoMensaje => archivoMensaje.ID).HasColumnName("id");
        builder.Property(archivoMensaje => archivoMensaje.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(archivoMensaje => archivoMensaje.IDTipoContenidoArchivo).HasColumnName("id_tipo_contenido_archivo").HasMaxLength(128);
        builder.Property(archivoMensaje => archivoMensaje.NombreArchivo).HasColumnName("nombre_archivo");
        builder.Property(archivoMensaje => archivoMensaje.TamanoBytes).HasColumnName("tamano_bytes");
        builder.Property(archivoMensaje => archivoMensaje.UbicacionArchivo).HasColumnName("ubicacion_archivo");
        builder.Property(archivoMensaje => archivoMensaje.ProveedorAlmacenamiento).HasColumnName("proveedor_almacenamiento").HasMaxLength(64);
        builder.Property(archivoMensaje => archivoMensaje.IdentificadorExternoArchivo).HasColumnName("identificador_externo_archivo").HasMaxLength(256);
        builder.Property(archivoMensaje => archivoMensaje.IDEstadoPreparacionArchivo)
            .HasColumnName("id_estado_preparacion_archivo")
            .HasMaxLength(32)
            .HasDefaultValue(EstadoPreparacionNoRequerido);
        builder.Property(archivoMensaje => archivoMensaje.UbicacionOrigen).HasColumnName("ubicacion_origen");
        builder.Property(archivoMensaje => archivoMensaje.IntentosPreparacion)
            .HasColumnName("intentos_preparacion")
            .HasDefaultValue(0);
        builder.Property(archivoMensaje => archivoMensaje.ErrorPreparacion)
            .HasColumnName("error_preparacion")
            .HasMaxLength(1000);
        builder.Property(archivoMensaje => archivoMensaje.FechaPreparacion).HasColumnName("fecha_preparacion");
        builder.Property(archivoMensaje => archivoMensaje.FechaCreacion).HasColumnName("fecha_creacion").HasColumnType("timestamp without time zone").HasDefaultValueSql("LOCALTIMESTAMP");

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(archivoMensaje => archivoMensaje.IDMensaje)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_archivos_mensaje_mensaje");

        builder.HasOne<DAOTipoContenidoArchivo>()
            .WithMany()
            .HasForeignKey(archivoMensaje => archivoMensaje.IDTipoContenidoArchivo)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_archivos_mensaje_tipo_contenido");

        builder.HasOne<DAOEstadoPreparacionArchivo>()
            .WithMany()
            .HasForeignKey(archivoMensaje => archivoMensaje.IDEstadoPreparacionArchivo)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("per_fk_archivos_mensaje_estado_preparacion");

        builder.HasIndex(archivoMensaje => archivoMensaje.IDEstadoPreparacionArchivo)
            .HasDatabaseName("per_ix_archivos_mensaje_estado_preparacion");
    }
}
