using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.Catalogo;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public class CategoriaConfiguracion : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> builder)
    {
        builder.ToTable("categorias", "pos");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").UseIdentityAlwaysColumn();

        builder.Property(c => c.Nombre).HasColumnName("nombre").HasMaxLength(100).IsRequired();
        builder.Property(c => c.Descripcion).HasColumnName("descripcion").HasMaxLength(255);
        builder.Property(c => c.Activo).HasColumnName("activo").IsRequired();

        builder.Property(c => c.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.Property(c => c.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").ValueGeneratedOnAddOrUpdate();

        builder.HasIndex(c => c.Nombre).IsUnique();
    }
}
