namespace ZProduct.Application.Operaciones;

public interface IOperacionesService
{
    Task<IReadOnlyList<ProductoParaVenta>> BuscarProductosParaVentaAsync(string? busqueda, CancellationToken cancellationToken = default);
    Task<ResultadoVenta> RegistrarVentaContadoAsync(
        IReadOnlyList<LineaVentaSolicitud> lineas, string metodoPago,
        decimal? montoRecibido, string? referencia, long usuarioActualId,
        CancellationToken cancellationToken = default);
    Task<ResultadoVenta> RegistrarVentaCreditoAsync(
        IReadOnlyList<LineaVentaSolicitud> lineas, long clienteId, DateOnly? fechaVencimiento,
        long usuarioActualId, CancellationToken cancellationToken = default);
    Task<ResultadoAnulacionVenta> AnularVentaAsync(
        long ventaId, string motivo, long usuarioActualId, bool confirmacionFisicaYFinanciera,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VentaResumen>> ListarVentasAsync(
        long usuarioActualId, FiltroHistorialVentas filtro, CancellationToken cancellationToken = default);
    Task<ComprobanteVenta?> ObtenerComprobanteAsync(long ventaId, long usuarioActualId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductoInventario>> ListarInventarioAsync(string? busqueda, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MovimientoListado>> ListarMovimientosAsync(long? productoId = null, CancellationToken cancellationToken = default);
    Task<ResultadoMovimiento> RegistrarMovimientoManualAsync(
        long productoId, string tipo, decimal cantidad, string motivo, bool esAjuste,
        long usuarioActualId, CancellationToken cancellationToken = default);
}
