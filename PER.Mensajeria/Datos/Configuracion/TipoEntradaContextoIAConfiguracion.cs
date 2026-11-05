using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Datos.Configuracion;

public class TipoEntradaContextoIAConfiguracion : IEntityTypeConfiguration<DAOTipoEntradaContextoIA>
{
    private readonly bool incluirDatos;

    public TipoEntradaContextoIAConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOTipoEntradaContextoIA> builder)
    {
        builder.ToTable("per_tipos_entrada_contexto_ia");
        builder.HasKey(tipoEntrada => tipoEntrada.ID);
        builder.Property(tipoEntrada => tipoEntrada.ID).HasColumnName("id").HasMaxLength(64);
        builder.Property(tipoEntrada => tipoEntrada.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOTipoEntradaContextoIA { ID = "mensaje_entrada", Descripcion = "Mensaje de entrada" },
                new DAOTipoEntradaContextoIA { ID = "decision_comando", Descripcion = "Decision de comando" },
                new DAOTipoEntradaContextoIA
                {
                    ID = "decision_consulta_mensajes_linea_anterior",
                    Descripcion = "Decision de consulta de mensajes de linea anterior"
                },
                new DAOTipoEntradaContextoIA { ID = "respuesta_final", Descripcion = "Respuesta final" },
                new DAOTipoEntradaContextoIA { ID = "no_responder", Descripcion = "No responder" },
                new DAOTipoEntradaContextoIA { ID = "error_intencion", Descripcion = "Error de intencion" },
                new DAOTipoEntradaContextoIA { ID = "resultado_comando", Descripcion = "Resultado de comando" },
                new DAOTipoEntradaContextoIA
                {
                    ID = "resultado_consulta_mensajes_linea_anterior",
                    Descripcion = "Resultado de consulta de mensajes de linea anterior"
                },
                new DAOTipoEntradaContextoIA { ID = "limite_ventana", Descripcion = "Limite de ventana" },
                new DAOTipoEntradaContextoIA
                {
                    ID = "resultado_validacion_salida",
                    Descripcion = "Resultado de validación de salida"
                },
                new DAOTipoEntradaContextoIA
                {
                    ID = "decision_ver_archivo",
                    Descripcion = "Decisión de ver archivo"
                },
                new DAOTipoEntradaContextoIA
                {
                    ID = "resultado_ver_archivo",
                    Descripcion = "Resultado de ver archivo"
                });
        }
    }
}
