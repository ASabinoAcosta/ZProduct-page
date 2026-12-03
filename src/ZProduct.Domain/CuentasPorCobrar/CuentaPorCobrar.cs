namespace ZProduct.Domain.CuentasPorCobrar;

/// <summary>Cuenta por cobrar 1:1 con una venta a crédito (tabla pos.cuentas_por_cobrar).</summary>
public sealed class CuentaPorCobrar
{
    public long Id { get; private set; }
    public long ClienteId { get; private set; }
    public long VentaId { get; private set; }
    public decimal MontoOriginal { get; private set; }
    public decimal SaldoPendiente { get; private set; }
    public DateTime FechaCreacion { get; private set; }
    public DateOnly? FechaVencimiento { get; private set; }
    public string Estado { get; private set; } = "PENDIENTE";
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private CuentaPorCobrar() { }

    public CuentaPorCobrar(long clienteId, long ventaId, decimal montoOriginal, DateOnly? fechaVencimiento)
    {
        if (clienteId <= 0 || ventaId <= 0) throw new ArgumentOutOfRangeException(nameof(clienteId));
        if (!DineroValido(montoOriginal) || montoOriginal <= 0) throw new ArgumentOutOfRangeException(nameof(montoOriginal));
        ClienteId = clienteId;
        VentaId = ventaId;
        MontoOriginal = montoOriginal;
        SaldoPendiente = montoOriginal;
        FechaVencimiento = fechaVencimiento;
        Estado = "PENDIENTE";
        FechaCreacion = DateTime.UtcNow;
    }

    public void AplicarAbono(decimal monto)
    {
        if (Estado != "PENDIENTE") throw new InvalidOperationException("La cuenta no está pendiente.");
        if (!DineroValido(monto) || monto <= 0 || monto > SaldoPendiente)
            throw new ArgumentOutOfRangeException(nameof(monto), "El abono debe ser positivo y no superar el saldo pendiente.");
        SaldoPendiente = decimal.Round(SaldoPendiente - monto, 2, MidpointRounding.AwayFromZero);
        if (SaldoPendiente == 0) Estado = "PAGADA";
    }

    /// <summary>
    /// Cancela el saldo pendiente por anulación de la venta de origen.
    /// El saldo se conserva en la auditoría antes del cambio; la cuenta queda sin deuda exigible.
    /// </summary>
    public void Anular()
    {
        if (Estado == "ANULADA")
            throw new InvalidOperationException("La cuenta por cobrar ya está anulada.");
        if (Estado is not ("PENDIENTE" or "PAGADA"))
            throw new InvalidOperationException("El estado de la cuenta no permite anularla.");

        SaldoPendiente = 0m;
        Estado = "ANULADA";
        UpdatedAt = DateTime.UtcNow;
    }

    private static bool DineroValido(decimal value)
        => value >= 0 && value <= 9999999999.99m && decimal.Round(value, 2) == value;
}
