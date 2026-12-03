using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZProduct.Domain.Auditoria;
using ZProduct.Domain.Seguridad;

namespace ZProduct.Infrastructure.Persistencia.Configuraciones;

public sealed class RegistroAuditoriaConfiguracion : IEntityTypeConfiguration<RegistroAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroAuditoria> builder)
    {
        builder.ToTable("auditoria", "pos");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(a => a.UsuarioId).HasColumnName("usuario_id").IsRequired();
        builder.Property(a => a.Accion).HasColumnName("accion").HasMaxLength(50).IsRequired();
        builder.Property(a => a.Entidad).HasColumnName("entidad").HasMaxLength(50).IsRequired();
        builder.Property(a => a.EntidadId).HasColumnName("entidad_id");
        builder.Property(a => a.DatosAntes).HasColumnName("datos_antes").HasColumnType("jsonb");
        builder.Property(a => a.DatosDespues).HasColumnName("datos_despues").HasColumnType("jsonb");
        builder.Property(a => a.Ip).HasColumnName("ip").HasColumnType("inet");
        builder.Property(a => a.Fecha).HasColumnName("fecha").HasColumnType("timestamptz").ValueGeneratedOnAdd();
        builder.HasOne<Usuario>().WithMany().HasForeignKey(a => a.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.Entidad, a.EntidadId });
        builder.HasIndex(a => new { a.UsuarioId, a.Fecha }).IsDescending(false, true);
    }
}
