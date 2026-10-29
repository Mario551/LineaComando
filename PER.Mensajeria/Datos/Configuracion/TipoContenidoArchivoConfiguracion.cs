using PER.Mensajeria.Entidad.Catalogos;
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
            builder.HasData(CatalogoTiposContenidoArchivo.Tipos.Select(tipo =>
                new DAOTipoContenidoArchivo
                {
                    ID = tipo.Mime,
                    Descripcion = tipo.Descripcion
                }));
        }
    }
}
