namespace ZProduct.Application.Operaciones;

public sealed record ProductoParaVenta(
    long Id, string Sku, string Nombre, decimal Precio, decimal Existencia, decimal StockMinimo);

public sealed record LineaVentaSolicitud(long ProductoId, decimal Cantidad);

public sealed record LineaComprobante(
    long ProductoId, string Sku, string Nombre, decimal Cantidad,
    decimal PrecioUnitario, decimal Importe);

public sealed record ComprobanteVenta(
    long Id, string Numero, DateTime FechaHora, string Cajero,
    decimal Subtotal, decimal Descuento, decimal Impuesto, decimal Total,
    string MetodoPago, decimal? MontoRecibido, decimal? Cambio,
    IReadOnlyList<LineaComprobante> Lineas, string Modalidad = "CONTADO", string? Cliente = null);

public sealed record ResultadoVenta(bool Exitoso, string Codigo, ComprobanteVenta? Comprobante = null);

public sealed record VentaResumen(
    long Id, string Numero, DateTime FechaHora, string Cajero,
    string Modalidad, string Estado, decimal Total, string MetodoPago, string? Cliente = null);

public sealed record ProductoInventario(
    long Id, string Sku, string Nombre, string Categoria,
    decimal Existencia, decimal StockMinimo, bool BajoMinimo);

public sealed record MovimientoListado(
    long Id, string Producto, string Sku, string Tipo, decimal Cantidad,
    string Motivo, string Usuario, DateTime Fecha, string? ReferenciaTipo);

public sealed record ResultadoMovimiento(bool Exitoso, string Codigo);
