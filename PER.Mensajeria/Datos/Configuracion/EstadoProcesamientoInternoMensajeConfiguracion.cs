using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class EstadoProcesamientoInternoMensajeConfiguracion : IEntityTypeConfiguration<DAOEstadoProcesamientoInternoMensaje>
{
    private readonly bool incluirDatos;

    public EstadoProcesamientoInternoMensajeConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOEstadoProcesamientoInternoMensaje> builder)
    {
        builder.ToTable("per_estados_procesamiento_interno_mensaje");
        builder.HasKey(estadoProcesamientoInternoMensaje => estadoProcesamientoInternoMensaje.ID);
        builder.Property(estadoProcesamientoInternoMensaje => estadoProcesamientoInternoMensaje.ID).HasColumnName("id").HasMaxLength(128);
        builder.Property(estadoProcesamientoInternoMensaje => estadoProcesamientoInternoMensaje.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOEstadoProcesamientoInternoMensaje { ID = "pendiente", Descripcion = "Pendiente" },
                new DAOEstadoProcesamientoInternoMensaje { ID = "en_proceso", Descripcion = "En proceso" },
                new DAOEstadoProcesamientoInternoMensaje { ID = "procesado", Descripcion = "Procesado" },
                new DAOEstadoProcesamientoInternoMensaje { ID = "error", Descripcion = "Error" });
        }
    }
}
