using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.Ventas;
using ZProduct.Domain.Seguridad;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public sealed class PagoVentaConfiguracion : IEntityTypeConfiguration<PagoVenta>
{
    public void Configure(EntityTypeBuilder<PagoVenta> builder)
    {
        builder.ToTable("pagos_venta", "pos");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(p => p.VentaId).HasColumnName("venta_id").IsRequired();
        builder.Property(p => p.MetodoPago).HasColumnName("metodo_pago").HasMaxLength(20).IsRequired();
        builder.Property(p => p.Monto).HasColumnName("monto").HasPrecision(12, 2).IsRequired();
        builder.Property(p => p.MontoRecibido).HasColumnName("monto_recibido").HasPrecision(12, 2);
        builder.Property(p => p.Cambio).HasColumnName("cambio").HasPrecision(12, 2);
        builder.Property(p => p.Referencia).HasColumnName("referencia").HasMaxLength(100);
        builder.Property(p => p.UsuarioId).HasColumnName("usuario_id").IsRequired();
        builder.Property(p => p.Fecha).HasColumnName("fecha").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.HasOne<Usuario>().WithMany().HasForeignKey(p => p.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
