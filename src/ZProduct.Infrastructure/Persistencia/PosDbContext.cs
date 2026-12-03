using Microsoft.EntityFrameworkCore;
using ZProduct.Domain.Catalogo;
using ZProduct.Domain.Seguridad;
using ZProduct.Domain.Ventas;
using ZProduct.Domain.Inventario;
using ZProduct.Domain.Auditoria;
using ZProduct.Domain.Comercial;
using ZProduct.Domain.CuentasPorCobrar;

namespace ZProduct.Infrastructure.Persistencia;

/// <summary>
/// Puerta de acceso a la base de datos zpage (esquema pos).
/// <para>
/// No crea ni modifica tablas: el esquema lo define database/zpage.sql.
/// Este contexto solo describe cómo se mapean las tablas existentes.
/// </para>
/// </summary>
public class PosDbContext : DbContext
{
    public PosDbContext(DbContextOptions<PosDbContext> options) : base(options)
    {
    }

    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Venta> Ventas => Set<Venta>();
    public DbSet<DetalleVenta> DetallesVenta => Set<DetalleVenta>();
    public DbSet<PagoVenta> PagosVenta => Set<PagoVenta>();
    public DbSet<Reembolso> Reembolsos => Set<Reembolso>();
    public DbSet<MovimientoInventario> MovimientosInventario => Set<MovimientoInventario>();
    public DbSet<RegistroAuditoria> Auditoria => Set<RegistroAuditoria>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<CuentaPorCobrar> CuentasPorCobrar => Set<CuentaPorCobrar>();
    public DbSet<Abono> Abonos => Set<Abono>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Aplica todas las clases IEntityTypeConfiguration<T> de este ensamblado.
        // Para añadir una entidad nueva basta con crear su configuración.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PosDbContext).Assembly);
    }
}
