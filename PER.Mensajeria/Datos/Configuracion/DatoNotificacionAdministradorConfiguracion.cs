using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class DatoNotificacionAdministradorConfiguracion
    : IEntityTypeConfiguration<DAODatoNotificacionAdministrador>
{
    public void Configure(EntityTypeBuilder<DAODatoNotificacionAdministrador> builder)
    {
        builder.ToTable("per_datos_notificacion_administrador");
        builder.HasKey(dato => dato.ID);
        builder.Property(dato => dato.ID).HasColumnName("id");
        builder.Property(dato => dato.IDNotificacionAdministrador).HasColumnName("id_notificacion_administrador");
        builder.Property(dato => dato.Orden).HasColumnName("orden");
        builder.Property(dato => dato.Clave).HasColumnName("clave").HasMaxLength(100);
        builder.Property(dato => dato.Valor).HasColumnName("valor");

        builder.HasIndex(dato => new { dato.IDNotificacionAdministrador, dato.Clave })
            .IsUnique()
            .HasDatabaseName("ux_datos_notificacion_administrador_clave");
    }
}
