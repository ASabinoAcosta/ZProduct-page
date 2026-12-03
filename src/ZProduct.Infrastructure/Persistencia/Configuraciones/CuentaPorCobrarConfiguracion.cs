using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.CuentasPorCobrar;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public sealed class CuentaPorCobrarConfiguracion : IEntityTypeConfiguration<CuentaPorCobrar>
{
    public void Configure(EntityTypeBuilder<CuentaPorCobrar> builder)
    {
        builder.ToTable("cuentas_por_cobrar", "pos");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.ClienteId).HasColumnName("cliente_id").IsRequired();
        builder.Property(x => x.VentaId).HasColumnName("venta_id").IsRequired();
        builder.Property(x => x.MontoOriginal).HasColumnName("monto_original").HasPrecision(12, 2).IsRequired();
        builder.Property(x => x.SaldoPendiente).HasColumnName("saldo_pendiente").HasPrecision(12, 2).IsRequired();
        builder.Property(x => x.FechaCreacion).HasColumnName("fecha_creacion").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.Property(x => x.FechaVencimiento).HasColumnName("fecha_vencimiento").HasColumnType("date");
        builder.Property(x => x.Estado).HasColumnName("estado").HasMaxLength(15).IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").ValueGeneratedOnAddOrUpdate();
        builder.HasOne<ZProduct.Domain.Comercial.Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ZProduct.Domain.Ventas.Venta>().WithMany().HasForeignKey(x => x.VentaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.VentaId).IsUnique();
        builder.HasIndex(x => new { x.ClienteId, x.Estado });
    }
}
