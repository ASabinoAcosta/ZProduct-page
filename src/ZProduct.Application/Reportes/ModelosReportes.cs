namespace ZProduct.Application.Reportes;

public sealed record OpcionReporte(long Id, string Etiqueta);

public sealed record FiltroReporteVentas(
    DateOnly Desde,
    DateOnly Hasta,
    long? CajeroId = null,
    long? ProductoId = null,
    string Modalidad = "TODAS");

public sealed record ReporteVentasPorCajero(long CajeroId, string Cajero, int CantidadVentas, decimal Importe);
public sealed record ReporteVentasPorModalidad(string Modalidad, int CantidadVentas, decimal Importe);
public sealed record ReporteVentasPorProducto(long ProductoId, string Sku, string Producto, decimal Cantidad, decimal Importe);

public sealed record ReporteVentasResultado(
    int CantidadVentas,
    decimal ImporteTotal,
    decimal TicketPromedio,
    int LineasVendidas,
    IReadOnlyList<ReporteVentasPorCajero> PorCajero,
    IReadOnlyList<ReporteVentasPorModalidad> PorModalidad,
    IReadOnlyList<ReporteVentasPorProducto> PorProducto);

public sealed record FiltroReporteInventario(DateOnly Desde, DateOnly Hasta, long? ProductoId = null);
public sealed record ReporteProductoInventario(
    long ProductoId, string Sku, string Producto, string Categoria,
    decimal Existencia, decimal StockMinimo, bool BajoMinimo);
public sealed record ReporteMovimientoInventario(
    DateTime Fecha, string Sku, string Producto, string Tipo, decimal Cantidad,
    string Motivo, string Usuario, string? ReferenciaTipo, long ProductoId);
public sealed record ReporteInventarioResultado(
    int ProductosActivos,
    int ProductosBajoMinimo,
    IReadOnlyList<ReporteProductoInventario> Productos,
    IReadOnlyList<ReporteMovimientoInventario> Movimientos);

public sealed record FiltroReporteCuentas(string Estado = "PENDIENTE", string? Busqueda = null);
public sealed record ReporteCuentaCliente(
    long ClienteId, string Cliente, int CuentasPendientes, decimal SaldoPendiente, decimal AbonosRegistrados);
public sealed record ReporteCuentaDetalle(
    long CuentaId, long ClienteId, string Cliente, string NumeroVenta,
    DateTime FechaCreacion, DateOnly? FechaVencimiento,
    decimal MontoOriginal, decimal SaldoPendiente, decimal Abonado,
    string Estado, int DiasAntiguedad, int DiasVencida);
public sealed record ReporteCuentasResultado(
    int CuentasPendientes,
    decimal SaldoPendienteTotal,
    decimal AbonosRegistrados,
    IReadOnlyList<ReporteCuentaCliente> PorCliente,
    IReadOnlyList<ReporteCuentaDetalle> Cuentas);

public sealed record FiltroReporteProductos(string? Busqueda = null, long? CategoriaId = null, string Estado = "ACTIVOS");
public sealed record ReporteProductoCatalogo(
    long Id, string Sku, string Nombre, string Categoria,
    decimal Costo, decimal Precio, decimal Existencia, decimal StockMinimo,
    bool Activo, bool BajoMinimo);
public sealed record ReporteProductosResultado(
    int TotalProductos, int ProductosActivos, int ProductosInactivos,
    int ProductosBajoMinimo, IReadOnlyList<ReporteProductoCatalogo> Productos);
