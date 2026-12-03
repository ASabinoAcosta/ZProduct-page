namespace ZProduct.Application.Dashboard;

public interface IDashboardService
{
    Task<ResumenDashboard> ObtenerResumenAsync(CancellationToken cancellationToken = default);
}
