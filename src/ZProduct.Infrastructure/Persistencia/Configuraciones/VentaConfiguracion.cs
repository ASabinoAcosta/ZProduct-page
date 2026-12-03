using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.Ventas;
using ZProduct.Domain.Seguridad;
using ZProduct.Domain.Comercial;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public sealed class VentaConfiguracion : IEntityTypeConfiguration<Venta>
{
    public void Configure(EntityTypeBuilder<Venta> builder)
    {
        builder.ToTable("ventas", "pos");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(v => v.Numero).HasColumnName("numero").HasMaxLength(20).IsRequired();
        builder.Property(v => v.FechaHora).HasColumnName("fecha_hora").HasColumnType("timestamptz").IsRequired();
        builder.Property(v => v.CajeroId).HasColumnName("cajero_id").IsRequired();
        builder.Property(v => v.ClienteId).HasColumnName("cliente_id");
        builder.Property(v => v.TurnoId).HasColumnName("turno_id");
        builder.Property(v => v.Modalidad).HasColumnName("modalidad").HasMaxLength(10).IsRequired();
        builder.Property(v => v.Subtotal).HasColumnName("subtotal").HasPrecision(12, 2).IsRequired();
        builder.Property(v => v.DescuentoTotal).HasColumnName("descuento_total").HasPrecision(12, 2).IsRequired();
        builder.Property(v => v.ImpuestoTotal).HasColumnName("impuesto_total").HasPrecision(12, 2).IsRequired();
        builder.Property(v => v.Total).HasColumnName("total").HasPrecision(12, 2).IsRequired();
        builder.Property(v => v.Estado).HasColumnName("estado").HasMaxLength(15).IsRequired();
        builder.Property(v => v.MotivoAnulacion).HasColumnName("motivo_anulacion").HasMaxLength(255);
        builder.Property(v => v.AnuladaPor).HasColumnName("anulada_por");
        builder.Property(v => v.AnuladaAt).HasColumnName("anulada_at").HasColumnType("timestamptz");
        builder.Property(v => v.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.Property(v => v.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").ValueGeneratedOnAddOrUpdate();
        builder.HasIndex(v => v.Numero).IsUnique();
        builder.HasIndex(v => v.FechaHora).IsDescending();
        builder.HasOne<Usuario>().WithMany().HasForeignKey(v => v.CajeroId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(v => v.AnuladaPor).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(v => v.ClienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(v => v.Detalles).WithOne().HasForeignKey(d => d.VentaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(v => v.Pagos).WithOne().HasForeignKey(p => p.VentaId).OnDelete(DeleteBehavior.Cascade);
    }
}
