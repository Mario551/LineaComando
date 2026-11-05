using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class TipoMensajeConfiguracion : IEntityTypeConfiguration<DAOTipoMensaje>
{
    private readonly bool incluirDatos;

    public TipoMensajeConfiguracion(bool incluirDatos = true)
    {
        this.incluirDatos = incluirDatos;
    }

    public void Configure(EntityTypeBuilder<DAOTipoMensaje> builder)
    {
        builder.ToTable("per_tipos_mensaje");
        builder.HasKey(tipoMensaje => tipoMensaje.ID);
        builder.Property(tipoMensaje => tipoMensaje.ID).HasColumnName("id").HasMaxLength(32);
        builder.Property(tipoMensaje => tipoMensaje.Descripcion).HasColumnName("descripcion");

        if (incluirDatos)
        {
            builder.HasData(
                new DAOTipoMensaje { ID = "texto", Descripcion = "Texto" },
                new DAOTipoMensaje { ID = "imagen", Descripcion = "Imagen" },
                new DAOTipoMensaje { ID = "audio", Descripcion = "Audio" },
                new DAOTipoMensaje { ID = "video", Descripcion = "Video" },
                new DAOTipoMensaje { ID = "documento", Descripcion = "Documento" },
                new DAOTipoMensaje { ID = "ubicacion", Descripcion = "Ubicacion" },
                new DAOTipoMensaje { ID = "no_soportado", Descripcion = "No soportado" },
                new DAOTipoMensaje { ID = "contacto", Descripcion = "Contacto" },
                new DAOTipoMensaje { ID = "reaccion", Descripcion = "Reacción" },
                new DAOTipoMensaje { ID = "respuesta_interactiva", Descripcion = "Respuesta interactiva" },
                new DAOTipoMensaje { ID = "formulario", Descripcion = "Formulario" },
                new DAOTipoMensaje { ID = "sticker", Descripcion = "Sticker" },
                new DAOTipoMensaje { ID = "pedido", Descripcion = "Pedido" },
                new DAOTipoMensaje { ID = "confirmacion_pago", Descripcion = "Confirmación de pago" },
                new DAOTipoMensaje { ID = "permiso_llamada", Descripcion = "Permiso de llamada" },
                new DAOTipoMensaje { ID = "autenticacion", Descripcion = "Autenticación" },
                new DAOTipoMensaje { ID = "botones", Descripcion = "Botones" },
                new DAOTipoMensaje { ID = "lista", Descripcion = "Lista" });
        }
    }
}
