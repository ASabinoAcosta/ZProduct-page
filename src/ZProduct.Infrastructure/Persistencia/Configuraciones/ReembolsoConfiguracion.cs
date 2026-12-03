using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.Seguridad;
using ZProduct.Domain.Ventas;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public sealed class ReembolsoConfiguracion : IEntityTypeConfiguration<Reembolso>
{
    public void Configure(EntityTypeBuilder<Reembolso> builder)
    {
        builder.ToTable("reembolsos", "pos");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.VentaId).HasColumnName("venta_id").IsRequired();
        builder.Property(x => x.PagoVentaId).HasColumnName("pago_venta_id");
        builder.Property(x => x.AbonoId).HasColumnName("abono_id");
        builder.Property(x => x.Monto).HasColumnName("monto").HasPrecision(12, 2).IsRequired();
        builder.Property(x => x.MetodoReembolso).HasColumnName("metodo_reembolso").HasMaxLength(20).IsRequired();
        builder.Property(x => x.Motivo).HasColumnName("motivo").HasMaxLength(255).IsRequired();
        builder.Property(x => x.UsuarioId).HasColumnName("usuario_id").IsRequired();
        builder.Property(x => x.Fecha).HasColumnName("fecha").HasColumnType("timestamptz").IsRequired();

        builder.HasOne<Venta>().WithMany().HasForeignKey(x => x.VentaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PagoVenta>().WithMany().HasForeignKey(x => x.PagoVentaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ZProduct.Domain.CuentasPorCobrar.Abono>().WithMany()
            .HasForeignKey(x => x.AbonoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.VentaId, x.Fecha }).IsDescending(false, true);
        builder.HasIndex(x => x.PagoVentaId).IsUnique().HasFilter("pago_venta_id IS NOT NULL");
        builder.HasIndex(x => x.AbonoId).IsUnique().HasFilter("abono_id IS NOT NULL");
    }
}
