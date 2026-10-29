using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class TipoMensajeConfiguracion : IEntityTypeConfiguration<DAOTipoMensaje>
{
    private readonly bool incluirDatos;

    public TipoMensajeConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOTipoMensaje> builder)
    {
        builder.ToTable("per_tipos_mensaje");
        builder.HasKey(tipoMensaje => tipoMensaje.ID);
        builder.Property(tipoMensaje => tipoMensaje.ID).HasColumnName("id").HasMaxLength(32);
        builder.Property(tipoMensaje => tipoMensaje.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOTipoMensaje { ID = "texto", Descripcion = "Texto" },
                new DAOTipoMensaje { ID = "imagen", Descripcion = "Imagen" },
                new DAOTipoMensaje { ID = "audio", Descripcion = "Audio" },
                new DAOTipoMensaje { ID = "video", Descripcion = "Video" },
                new DAOTipoMensaje { ID = "documento", Descripcion = "Documento" },
                new DAOTipoMensaje { ID = "ubicacion", Descripcion = "Ubicacion" },
                new DAOTipoMensaje { ID = "no_soportado", Descripcion = "No soportado" });
        }
    }
}
