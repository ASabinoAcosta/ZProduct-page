using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.CuentasPorCobrar;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public sealed class AbonoConfiguracion : IEntityTypeConfiguration<Abono>
{
    public void Configure(EntityTypeBuilder<Abono> builder)
    {
        builder.ToTable("abonos", "pos");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.CuentaPorCobrarId).HasColumnName("cuenta_por_cobrar_id").IsRequired();
        builder.Property(x => x.Monto).HasColumnName("monto").HasPrecision(12, 2).IsRequired();
        builder.Property(x => x.MetodoPago).HasColumnName("metodo_pago").HasMaxLength(20).IsRequired();
        builder.Property(x => x.Referencia).HasColumnName("referencia").HasMaxLength(100);
        builder.Property(x => x.UsuarioId).HasColumnName("usuario_id").IsRequired();
        builder.Property(x => x.Fecha).HasColumnName("fecha").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.Property(x => x.Estado).HasColumnName("estado").HasMaxLength(15).IsRequired();
        builder.HasOne<CuentaPorCobrar>().WithMany().HasForeignKey(x => x.CuentaPorCobrarId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ZProduct.Domain.Seguridad.Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CuentaPorCobrarId, x.Fecha }).IsDescending(false, true);
    }
}
