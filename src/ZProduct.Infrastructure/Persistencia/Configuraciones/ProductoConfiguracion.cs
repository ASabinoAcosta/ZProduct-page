using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.Catalogo;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public class ProductoConfiguracion : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> builder)
    {
        builder.ToTable("productos", "pos");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id").UseIdentityAlwaysColumn();

        builder.Property(p => p.Sku).HasColumnName("sku").HasMaxLength(50).IsRequired();
        builder.Property(p => p.Nombre).HasColumnName("nombre").HasMaxLength(150).IsRequired();
        // El SQL usa 'text' sin longitud máxima para la descripción.
        builder.Property(p => p.Descripcion).HasColumnName("descripcion").HasColumnType("text");

        // Dinero: numeric(12,2) -> decimal con 2 decimales.
        builder.Property(p => p.Costo).HasColumnName("costo").HasPrecision(12, 2).IsRequired();
        builder.Property(p => p.Precio).HasColumnName("precio").HasPrecision(12, 2).IsRequired();

        // Cantidades: numeric(12,3) -> decimal con 3 decimales (DP-08 pendiente).
        builder.Property(p => p.Existencia).HasColumnName("existencia").HasPrecision(12, 3).IsRequired();
        builder.Property(p => p.StockMinimo).HasColumnName("stock_minimo").HasPrecision(12, 3).IsRequired();

        builder.Property(p => p.Activo).HasColumnName("activo").IsRequired();
        builder.Property(p => p.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.Property(p => p.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").ValueGeneratedOnAddOrUpdate();

        builder.HasIndex(p => p.Sku).IsUnique();

        // Clave foránea productos.categoria_id -> categorias.id (obligatoria, ON DELETE RESTRICT).
        builder.Property(p => p.CategoriaId).HasColumnName("categoria_id");
        builder.HasOne(p => p.Categoria)
               .WithMany()
               .HasForeignKey(p => p.CategoriaId)
               .OnDelete(DeleteBehavior.Restrict);

        // impuesto_id es nullable y no tiene entidad Impuesto todavía: solo se mapea la columna.
        // Su clave foránea hacia 'impuestos' se añadirá con la entidad Impuesto (fuera de este hito).
        builder.Property(p => p.ImpuestoId).HasColumnName("impuesto_id");
    }
}
