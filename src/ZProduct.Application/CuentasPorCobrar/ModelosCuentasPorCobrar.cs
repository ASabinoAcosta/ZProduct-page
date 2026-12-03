namespace ZProduct.Application.CuentasPorCobrar;

public sealed record CuentaPorCobrarListado(long Id, long VentaId, string NumeroVenta,
    long ClienteId, string Cliente, string? Telefono, string Cajero,
    DateTime FechaCreacion, DateOnly? FechaVencimiento, decimal MontoOriginal,
    decimal SaldoPendiente, string Estado);

public sealed record AbonoListado(long Id, decimal Monto, string MetodoPago,
    string? Referencia, string Usuario, DateTime Fecha, string Estado);

public sealed record ResultadoAbono(bool Exitoso, string Codigo, decimal? SaldoPendiente = null);
