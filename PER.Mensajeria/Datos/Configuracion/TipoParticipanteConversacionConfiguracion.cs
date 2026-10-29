using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class TipoParticipanteConversacionConfiguracion : IEntityTypeConfiguration<DAOTipoParticipanteConversacion>
{
    private readonly bool incluirDatos;

    public TipoParticipanteConversacionConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOTipoParticipanteConversacion> builder)
    {
        builder.ToTable("per_tipos_participante_conversacion");
        builder.HasKey(tipoParticipanteConversacion => tipoParticipanteConversacion.ID);
        builder.Property(tipoParticipanteConversacion => tipoParticipanteConversacion.ID).HasColumnName("id").HasMaxLength(32);
        builder.Property(tipoParticipanteConversacion => tipoParticipanteConversacion.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOTipoParticipanteConversacion { ID = "telefono", Descripcion = "Telefono" },
                new DAOTipoParticipanteConversacion { ID = "usuario", Descripcion = "Usuario" },
                new DAOTipoParticipanteConversacion { ID = "sesion", Descripcion = "Sesion" },
                new DAOTipoParticipanteConversacion { ID = "api_cliente", Descripcion = "Cliente API" });
        }
    }
}
