namespace ZProduct.Domain.CuentasPorCobrar;

/// <summary>Pago parcial o total aplicado a una cuenta por cobrar (tabla pos.abonos).</summary>
public sealed class Abono
{
    private static readonly HashSet<string> MetodosPermitidos = new(StringComparer.Ordinal)
        { "EFECTIVO", "TARJETA", "TRANSFERENCIA", "OTRO" };

    public long Id { get; private set; }
    public long CuentaPorCobrarId { get; private set; }
    public decimal Monto { get; private set; }
    public string MetodoPago { get; private set; } = string.Empty;
    public string? Referencia { get; private set; }
    public long UsuarioId { get; private set; }
    public DateTime Fecha { get; private set; }
    public string Estado { get; private set; } = "ACTIVO";

    private Abono() { }

    /// <summary>Marca el abono como anulado cuando su importe se devuelve al cliente.</summary>
    public void Anular()
    {
        if (Estado != "ACTIVO")
            throw new InvalidOperationException("Solo se pueden anular abonos activos.");
        Estado = "ANULADO";
    }

    public Abono(long cuentaPorCobrarId, decimal monto, string metodoPago, string? referencia, long usuarioId)
    {
        metodoPago = (metodoPago ?? string.Empty).Trim().ToUpperInvariant();
        referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        if (cuentaPorCobrarId <= 0 || usuarioId <= 0) throw new ArgumentOutOfRangeException(nameof(cuentaPorCobrarId));
        if (monto <= 0 || monto > 9999999999.99m || decimal.Round(monto, 2) != monto)
            throw new ArgumentOutOfRangeException(nameof(monto));
        if (!MetodosPermitidos.Contains(metodoPago)) throw new ArgumentException("Método de pago no válido.", nameof(metodoPago));
        if (referencia?.Length > 100) throw new ArgumentOutOfRangeException(nameof(referencia));
        CuentaPorCobrarId = cuentaPorCobrarId;
        Monto = monto;
        MetodoPago = metodoPago;
        Referencia = referencia;
        UsuarioId = usuarioId;
        Fecha = DateTime.UtcNow;
        Estado = "ACTIVO";
    }
}
