using PER.Mensajeria.Entidad.DAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PER.Mensajeria.Datos.Configuracion;

public class PedidoMensajeConfiguracion : IEntityTypeConfiguration<DAOPedidoMensaje>
{
    public void Configure(EntityTypeBuilder<DAOPedidoMensaje> builder)
    {
        builder.ToTable("per_pedidos_mensaje");
        builder.HasKey(pedido => pedido.ID)
            .HasName("per_pk_pedidos_mensaje");
        builder.Property(pedido => pedido.ID).HasColumnName("id");
        builder.Property(pedido => pedido.IDMensaje).HasColumnName("id_mensaje");
        builder.Property(pedido => pedido.IdentificadorCatalogo)
            .HasColumnName("identificador_catalogo")
            .HasMaxLength(128);

        builder.HasOne<DAOMensaje>()
            .WithMany()
            .HasForeignKey(pedido => pedido.IDMensaje)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_pedidos_mensaje_mensaje");

        builder.HasMany(pedido => pedido.Productos)
            .WithOne()
            .HasForeignKey(producto => producto.IDPedidoMensaje)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("per_fk_productos_pedido_mensaje_pedido");

        builder.HasIndex(pedido => pedido.IDMensaje)
            .IsUnique()
            .HasDatabaseName("per_uk_pedidos_mensaje_mensaje");
    }
}
