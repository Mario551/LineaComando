using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class ProductoPedidoMensajeConfiguracion
    : IEntityTypeConfiguration<DAOProductoPedidoMensaje>
{
    public void Configure(EntityTypeBuilder<DAOProductoPedidoMensaje> builder)
    {
        builder.ToTable("per_productos_pedido_mensaje");
        builder.HasKey(producto => producto.ID)
            .HasName("per_pk_productos_pedido_mensaje");
        builder.Property(producto => producto.ID).HasColumnName("id");
        builder.Property(producto => producto.IDPedidoMensaje).HasColumnName("id_pedido_mensaje");
        builder.Property(producto => producto.Orden).HasColumnName("orden");
        builder.Property(producto => producto.IdentificadorProducto)
            .HasColumnName("identificador_producto")
            .HasMaxLength(128);
        builder.Property(producto => producto.Cantidad).HasColumnName("cantidad");
        builder.Property(producto => producto.PrecioUnitario)
            .HasColumnName("precio_unitario")
            .HasPrecision(18, 4);
        builder.Property(producto => producto.Moneda).HasColumnName("moneda").HasMaxLength(3);

        builder.HasIndex(producto => new { producto.IDPedidoMensaje, producto.Orden })
            .HasDatabaseName("per_ix_productos_pedido_mensaje_pedido_orden");
    }
}
