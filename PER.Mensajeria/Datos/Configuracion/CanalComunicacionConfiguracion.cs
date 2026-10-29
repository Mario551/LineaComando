using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace PER.Mensajeria.Datos.Configuracion;

public class CanalComunicacionConfiguracion : IEntityTypeConfiguration<DAOCanalComunicacion>
{
    private readonly bool incluirDatos;

    public CanalComunicacionConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOCanalComunicacion> builder)
    {
        builder.ToTable("per_canales_comunicacion");
        builder.HasKey(canalComunicacion => canalComunicacion.ID);
        builder.Property(canalComunicacion => canalComunicacion.ID)
            .HasColumnName("id")
            .UseIdentityByDefaultColumn()
            .HasIdentityOptions(startValue: 4);
        builder.Property(canalComunicacion => canalComunicacion.Canal).HasColumnName("canal").HasMaxLength(64);
        builder.Property(canalComunicacion => canalComunicacion.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOCanalComunicacion { ID = 1, Canal = "whatsapp", Descripcion = "WhatsApp" },
                new DAOCanalComunicacion { ID = 2, Canal = "web", Descripcion = "Web" },
                new DAOCanalComunicacion { ID = 3, Canal = "api", Descripcion = "API" });
        }
    }
}
