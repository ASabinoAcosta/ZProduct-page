using Microsoft.EntityFrameworkCore;
using ZProduct.Application.Dashboard;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Infrastructure.Dashboard;

public sealed class DashboardService(IDbContextFactory<PosDbContext> contextFactory) : IDashboardService
{
    public async Task<ResumenDashboard> ObtenerResumenAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var productosActivos = await db.Productos.CountAsync(p => p.Activo, cancellationToken);
        var categorias = await db.Categorias.CountAsync(cancellationToken);
        var usuariosActivos = await db.Usuarios.CountAsync(u => u.Activo, cancellationToken);

        return new ResumenDashboard(productosActivos, categorias, usuariosActivos);
    }
}
