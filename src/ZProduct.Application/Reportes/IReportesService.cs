namespace ZProduct.Application.Reportes;

public interface IReportesService
{
    Task<IReadOnlyList<OpcionReporte>> ListarCajerosAsync(long usuarioActualId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OpcionReporte>> ListarProductosAsync(long usuarioActualId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OpcionReporte>> ListarCategoriasAsync(long usuarioActualId, CancellationToken cancellationToken = default);

    Task<ReporteVentasResultado> ObtenerVentasAsync(
        long usuarioActualId, FiltroReporteVentas filtro, CancellationToken cancellationToken = default);
    Task<ReporteInventarioResultado> ObtenerInventarioAsync(
        long usuarioActualId, FiltroReporteInventario filtro, CancellationToken cancellationToken = default);
    Task<ReporteCuentasResultado> ObtenerCuentasPorCobrarAsync(
        long usuarioActualId, FiltroReporteCuentas filtro, CancellationToken cancellationToken = default);
    Task<ReporteProductosResultado> ObtenerProductosAsync(
        long usuarioActualId, FiltroReporteProductos filtro, CancellationToken cancellationToken = default);
}
