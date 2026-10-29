using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class TipoProcesamientoInternoMensajeConfiguracion : IEntityTypeConfiguration<DAOTipoProcesamientoInternoMensaje>
{
    private readonly bool incluirDatos;

    public TipoProcesamientoInternoMensajeConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOTipoProcesamientoInternoMensaje> builder)
    {
        builder.ToTable("per_tipos_procesamiento_interno_mensaje");
        builder.HasKey(tipoProcesamientoInternoMensaje => tipoProcesamientoInternoMensaje.ID);
        builder.Property(tipoProcesamientoInternoMensaje => tipoProcesamientoInternoMensaje.ID).HasColumnName("id").HasMaxLength(128);
        builder.Property(tipoProcesamientoInternoMensaje => tipoProcesamientoInternoMensaje.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOTipoProcesamientoInternoMensaje
                {
                    ID = "orquestar_entrada",
                    Descripcion = "Orquestar mensaje de entrada"
                });
        }
    }
}
