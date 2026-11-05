using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class TipoDatoContactoConfiguracion : IEntityTypeConfiguration<DAOTipoDatoContacto>
{
    private readonly bool incluirDatos;

    public TipoDatoContactoConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOTipoDatoContacto> builder)
    {
        builder.ToTable("per_tipos_dato_contacto");
        builder.HasKey(tipoDatoContacto => tipoDatoContacto.ID)
            .HasName("per_pk_tipos_dato_contacto");
        builder.Property(tipoDatoContacto => tipoDatoContacto.ID).HasColumnName("id").HasMaxLength(32);
        builder.Property(tipoDatoContacto => tipoDatoContacto.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOTipoDatoContacto { ID = "telefono", Descripcion = "Telefono" },
                new DAOTipoDatoContacto { ID = "email", Descripcion = "Email" },
                new DAOTipoDatoContacto { ID = "url", Descripcion = "Url" });
        }
    }
}
