using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PER.Mensajeria.Entidad.Catalogos;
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
                new DAOTipoEntradaContextoIA { ID = TipoEntradaContextoIAConstante.MensajeEntrada, Descripcion = "Mensaje de entrada" },
                new DAOTipoEntradaContextoIA { ID = TipoEntradaContextoIAConstante.DecisionComando, Descripcion = "Decision de comando" },
                new DAOTipoEntradaContextoIA
                {
                    ID = TipoEntradaContextoIAConstante.DecisionConsultaMensajesLineaAnterior,
                    Descripcion = "Decision de consulta de mensajes de linea anterior"
                },
                new DAOTipoEntradaContextoIA { ID = TipoEntradaContextoIAConstante.RespuestaFinal, Descripcion = "Respuesta final" },
                new DAOTipoEntradaContextoIA { ID = TipoEntradaContextoIAConstante.NoResponder, Descripcion = "No responder" },
                new DAOTipoEntradaContextoIA { ID = TipoEntradaContextoIAConstante.ErrorIntencion, Descripcion = "Error de intencion" },
                new DAOTipoEntradaContextoIA { ID = TipoEntradaContextoIAConstante.ResultadoComando, Descripcion = "Resultado de comando" },
                new DAOTipoEntradaContextoIA
                {
                    ID = TipoEntradaContextoIAConstante.ResultadoConsultaMensajesLineaAnterior,
                    Descripcion = "Resultado de consulta de mensajes de linea anterior"
                },
                new DAOTipoEntradaContextoIA { ID = TipoEntradaContextoIAConstante.LimiteVentana, Descripcion = "Limite de ventana" },
                new DAOTipoEntradaContextoIA
                {
                    ID = TipoEntradaContextoIAConstante.ResultadoValidacionSalida,
                    Descripcion = "Resultado de validación de salida"
                },
                new DAOTipoEntradaContextoIA
                {
                    ID = TipoEntradaContextoIAConstante.DecisionVerArchivo,
                    Descripcion = "Decisión de ver archivo"
                },
                new DAOTipoEntradaContextoIA
                {
                    ID = TipoEntradaContextoIAConstante.ResultadoVerArchivo,
                    Descripcion = "Resultado de ver archivo"
                });
        }
    }
}
