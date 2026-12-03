using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.Seguridad;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public class RolConfiguracion : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> builder)
    {
        builder.ToTable("roles", "pos");

        builder.HasKey(r => r.Id);
        // GENERATED ALWAYS AS IDENTITY: la base de datos genera el valor.
        builder.Property(r => r.Id).HasColumnName("id").UseIdentityAlwaysColumn();

        builder.Property(r => r.Nombre).HasColumnName("nombre").HasMaxLength(50).IsRequired();
        builder.Property(r => r.Descripcion).HasColumnName("descripcion").HasMaxLength(255);

        // Timestamps con DEFAULT now() en la base de datos. EF no los envía al insertar.
        builder.Property(r => r.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.Property(r => r.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").ValueGeneratedOnAddOrUpdate();

        builder.HasIndex(r => r.Nombre).IsUnique();
    }
}
