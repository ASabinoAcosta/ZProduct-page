using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.Seguridad;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuarios", "pos");

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).HasColumnName("id").UseIdentityAlwaysColumn();

        builder.Property(u => u.Nombre).HasColumnName("nombre").HasMaxLength(150).IsRequired();
        builder.Property(u => u.Username).HasColumnName("username").HasMaxLength(50).IsRequired();
        builder.Property(u => u.Email).HasColumnName("email").HasMaxLength(150);
        builder.Property(u => u.PasswordHash).HasColumnName("password_hash").HasMaxLength(255).IsRequired();
        builder.Property(u => u.Activo).HasColumnName("activo").IsRequired();
        builder.Property(u => u.UltimoAcceso).HasColumnName("ultimo_acceso").HasColumnType("timestamptz");

        builder.Property(u => u.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.Property(u => u.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").ValueGeneratedOnAddOrUpdate();

        // Restricciones únicas del SQL (username y email son UNIQUE).
        builder.HasIndex(u => u.Username).IsUnique();
        builder.HasIndex(u => u.Email).IsUnique();

        // Clave foránea usuarios.rol_id -> roles.id, ON DELETE RESTRICT como en el SQL.
        builder.Property(u => u.RolId).HasColumnName("rol_id");
        builder.HasOne(u => u.Rol)
               .WithMany()
               .HasForeignKey(u => u.RolId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
