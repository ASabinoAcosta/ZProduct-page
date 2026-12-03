using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.Inventario;
using ZProduct.Domain.Seguridad;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public sealed class MovimientoInventarioConfiguracion : IEntityTypeConfiguration<MovimientoInventario>
{
    public void Configure(EntityTypeBuilder<MovimientoInventario> builder)
    {
        builder.ToTable("movimientos_inventario", "pos");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(m => m.ProductoId).HasColumnName("producto_id").IsRequired();
        builder.Property(m => m.Tipo).HasColumnName("tipo").HasMaxLength(20).IsRequired();
        builder.Property(m => m.Cantidad).HasColumnName("cantidad").HasPrecision(12, 3).IsRequired();
        builder.Property(m => m.Motivo).HasColumnName("motivo").HasMaxLength(255).IsRequired();
        builder.Property(m => m.ReferenciaTipo).HasColumnName("referencia_tipo").HasMaxLength(20);
        builder.Property(m => m.ReferenciaId).HasColumnName("referencia_id");
        builder.Property(m => m.UsuarioId).HasColumnName("usuario_id").IsRequired();
        builder.Property(m => m.Fecha).HasColumnName("fecha").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.Property(m => m.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.HasOne(m => m.Producto).WithMany().HasForeignKey(m => m.ProductoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(m => m.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.ProductoId, m.Fecha }).IsDescending(false, true);
        builder.HasIndex(m => new { m.ReferenciaTipo, m.ReferenciaId });
    }
}
