using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class EstadoEnvioMensajeConfiguracion : IEntityTypeConfiguration<DAOEstadoEnvioMensaje>
{
    private readonly bool incluirDatos;

    public EstadoEnvioMensajeConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOEstadoEnvioMensaje> builder)
    {
        builder.ToTable("per_estados_envio_mensaje");
        builder.HasKey(estadoEnvioMensaje => estadoEnvioMensaje.ID);
        builder.Property(estadoEnvioMensaje => estadoEnvioMensaje.ID).HasColumnName("id").HasMaxLength(32);
        builder.Property(estadoEnvioMensaje => estadoEnvioMensaje.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOEstadoEnvioMensaje { ID = "pendiente", Descripcion = "Pendiente" },
                new DAOEstadoEnvioMensaje { ID = "enviado", Descripcion = "Enviado" },
                new DAOEstadoEnvioMensaje { ID = "entregado", Descripcion = "Entregado" },
                new DAOEstadoEnvioMensaje { ID = "leido", Descripcion = "Leido" },
                new DAOEstadoEnvioMensaje { ID = "no_entregado", Descripcion = "No entregado" },
                new DAOEstadoEnvioMensaje { ID = "fallido", Descripcion = "Fallido" },
                new DAOEstadoEnvioMensaje
                {
                    ID = "bloqueado_ventana",
                    Descripcion = "Bloqueado por la ventana de 24 h"
                });
        }
    }
}
