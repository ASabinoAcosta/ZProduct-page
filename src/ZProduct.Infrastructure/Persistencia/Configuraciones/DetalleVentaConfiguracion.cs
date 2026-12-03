using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.Ventas;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public sealed class DetalleVentaConfiguracion : IEntityTypeConfiguration<DetalleVenta>
{
    public void Configure(EntityTypeBuilder<DetalleVenta> builder)
    {
        builder.ToTable("detalle_ventas", "pos");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(d => d.VentaId).HasColumnName("venta_id").IsRequired();
        builder.Property(d => d.ProductoId).HasColumnName("producto_id").IsRequired();
        builder.Property(d => d.Cantidad).HasColumnName("cantidad").HasPrecision(12, 3).IsRequired();
        builder.Property(d => d.PrecioUnitario).HasColumnName("precio_unitario").HasPrecision(12, 2).IsRequired();
        builder.Property(d => d.DescuentoLinea).HasColumnName("descuento_linea").HasPrecision(12, 2).IsRequired();
        builder.Property(d => d.ImpuestoMonto).HasColumnName("impuesto_monto").HasPrecision(12, 2).IsRequired();
        builder.Property(d => d.ImporteLinea).HasColumnName("importe_linea").HasPrecision(12, 2).IsRequired();
        builder.HasOne(d => d.Producto).WithMany().HasForeignKey(d => d.ProductoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => new { d.VentaId, d.ProductoId }).IsUnique();
        builder.HasIndex(d => d.ProductoId);
    }
}
