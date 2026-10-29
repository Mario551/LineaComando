using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class TipoContenidoArchivoConfiguracion : IEntityTypeConfiguration<DAOTipoContenidoArchivo>
{
    private readonly bool incluirDatos;

    public TipoContenidoArchivoConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOTipoContenidoArchivo> builder)
    {
        builder.ToTable("per_tipos_contenido_archivo");
        builder.HasKey(tipoContenidoArchivo => tipoContenidoArchivo.ID);
        builder.Property(tipoContenidoArchivo => tipoContenidoArchivo.ID).HasColumnName("id").HasMaxLength(128);
        builder.Property(tipoContenidoArchivo => tipoContenidoArchivo.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOTipoContenidoArchivo { ID = "image/jpeg", Descripcion = "Imagen JPEG" },
                new DAOTipoContenidoArchivo { ID = "image/png", Descripcion = "Imagen PNG" },
                new DAOTipoContenidoArchivo { ID = "audio/ogg", Descripcion = "Audio OGG" },
                new DAOTipoContenidoArchivo { ID = "audio/mpeg", Descripcion = "Audio MPEG" },
                new DAOTipoContenidoArchivo { ID = "video/mp4", Descripcion = "Video MP4" },
                new DAOTipoContenidoArchivo { ID = "application/pdf", Descripcion = "Documento PDF" });
        }
    }
}
