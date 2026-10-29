using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class EstadoNotificacionAdministradorConfiguracion
    : IEntityTypeConfiguration<DAOEstadoNotificacionAdministrador>
{
    private readonly bool incluirDatos;

    public EstadoNotificacionAdministradorConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOEstadoNotificacionAdministrador> builder)
    {
        builder.ToTable("per_estados_notificacion_administrador");
        builder.HasKey(estadoNotificacion => estadoNotificacion.ID);
        builder.Property(estadoNotificacion => estadoNotificacion.ID).HasColumnName("id").HasMaxLength(32);
        builder.Property(estadoNotificacion => estadoNotificacion.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOEstadoNotificacionAdministrador { ID = "pendiente", Descripcion = "Pendiente" },
                new DAOEstadoNotificacionAdministrador { ID = "en_proceso", Descripcion = "En proceso" },
                new DAOEstadoNotificacionAdministrador { ID = "enviada", Descripcion = "Enviada" },
                new DAOEstadoNotificacionAdministrador { ID = "fallida", Descripcion = "Fallida" });
        }
    }
}
