using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class TipoNotificacionAdministradorConfiguracion
    : IEntityTypeConfiguration<DAOTipoNotificacionAdministrador>
{
    private readonly bool incluirDatos;

    public TipoNotificacionAdministradorConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOTipoNotificacionAdministrador> builder)
    {
        builder.ToTable("per_tipos_notificacion_administrador");
        builder.HasKey(tipoNotificacion => tipoNotificacion.ID);
        builder.Property(tipoNotificacion => tipoNotificacion.ID).HasColumnName("id").HasMaxLength(64);
        builder.Property(tipoNotificacion => tipoNotificacion.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOTipoNotificacionAdministrador
                {
                    ID = "mensaje_no_soportado",
                    Descripcion = "Mensaje no soportado"
                },
                new DAOTipoNotificacionAdministrador
                {
                    ID = "mensaje_no_entregado",
                    Descripcion = "Mensaje no entregado"
                },
                new DAOTipoNotificacionAdministrador
                {
                    ID = "limite_iteraciones_alcanzado",
                    Descripcion = "Límite de iteraciones alcanzado"
                },
                new DAOTipoNotificacionAdministrador
                {
                    ID = "envio_multimedia_fallido",
                    Descripcion = "Envío multimedia fallido"
                },
                new DAOTipoNotificacionAdministrador
                {
                    ID = "envio_bloqueado_ventana",
                    Descripcion = "Envío bloqueado por la ventana de 24 h"
                });
        }
    }
}
