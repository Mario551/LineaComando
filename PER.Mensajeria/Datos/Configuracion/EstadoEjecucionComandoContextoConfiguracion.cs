using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Configuracion;

public class EstadoEjecucionComandoContextoConfiguracion : IEntityTypeConfiguration<DAOEstadoEjecucionComandoContexto>
{
    private readonly bool incluirDatos;

    public EstadoEjecucionComandoContextoConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOEstadoEjecucionComandoContexto> builder)
    {
        builder.ToTable("per_estados_ejecucion_comando_contexto");
        builder.HasKey(estado => estado.ID);
        builder.Property(estado => estado.ID).HasColumnName("id").HasMaxLength(32);
        builder.Property(estado => estado.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOEstadoEjecucionComandoContexto
                {
                    ID = "preparada",
                    Descripcion = "Preparada para encolar"
                },
                new DAOEstadoEjecucionComandoContexto
                {
                    ID = "encolando",
                    Descripcion = "Solicitud de encolado iniciada"
                },
                new DAOEstadoEjecucionComandoContexto
                {
                    ID = "encolada",
                    Descripcion = "Encolada en el proveedor externo"
                },
                new DAOEstadoEjecucionComandoContexto
                {
                    ID = "abandonando",
                    Descripcion = "Abandono del intento externo en curso"
                },
                new DAOEstadoEjecucionComandoContexto
                {
                    ID = "completada",
                    Descripcion = "Ejecucion completada"
                },
                new DAOEstadoEjecucionComandoContexto
                {
                    ID = "fallida",
                    Descripcion = "Ejecucion terminada con error"
                },
                new DAOEstadoEjecucionComandoContexto
                {
                    ID = "abandonada",
                    Descripcion = "Ejecucion reemplazada por un reintento"
                },
                new DAOEstadoEjecucionComandoContexto
                {
                    ID = "incierta",
                    Descripcion = "No se pudo determinar la ejecucion externa"
                });
        }
    }
}
