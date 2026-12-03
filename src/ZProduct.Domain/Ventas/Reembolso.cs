namespace ZProduct.Domain.Ventas;

/// <summary>
/// Registro inmutable de dinero devuelto al anular una venta. Cada fila identifica
/// exactamente el pago contado o el abono de crédito que origina el reembolso.
/// </summary>
public sealed class Reembolso
{
    private static readonly HashSet<string> MetodosPermitidos = new(StringComparer.Ordinal)
        { "EFECTIVO", "TARJETA", "TRANSFERENCIA", "OTRO" };

    public long Id { get; private set; }
    public long VentaId { get; private set; }
    public long? PagoVentaId { get; private set; }
    public long? AbonoId { get; private set; }
    public decimal Monto { get; private set; }
    public string MetodoReembolso { get; private set; } = string.Empty;
    public string Motivo { get; private set; } = string.Empty;
    public long UsuarioId { get; private set; }
    public DateTime Fecha { get; private set; }

    private Reembolso() { }

    public Reembolso(long ventaId, long? pagoVentaId, long? abonoId, decimal monto,
        string metodoReembolso, string motivo, long usuarioId)
    {
        metodoReembolso = (metodoReembolso ?? string.Empty).Trim().ToUpperInvariant();
        motivo = (motivo ?? string.Empty).Trim();
        if (ventaId <= 0 || usuarioId <= 0) throw new ArgumentOutOfRangeException(nameof(ventaId));
        if ((pagoVentaId.HasValue && pagoVentaId.Value <= 0) || (abonoId.HasValue && abonoId.Value <= 0))
            throw new ArgumentOutOfRangeException(nameof(pagoVentaId));
        if (pagoVentaId.HasValue == abonoId.HasValue)
            throw new ArgumentException("El reembolso debe corresponder a un pago de venta o a un abono, pero no a ambos.");
        if (monto <= 0 || monto > 9999999999.99m || decimal.Round(monto, 2) != monto)
            throw new ArgumentOutOfRangeException(nameof(monto));
        if (!MetodosPermitidos.Contains(metodoReembolso))
            throw new ArgumentException("Método de reembolso no válido.", nameof(metodoReembolso));
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);
        if (motivo.Length > 255) throw new ArgumentOutOfRangeException(nameof(motivo));

        VentaId = ventaId;
        PagoVentaId = pagoVentaId;
        AbonoId = abonoId;
        Monto = monto;
        MetodoReembolso = metodoReembolso;
        Motivo = motivo;
        UsuarioId = usuarioId;
        Fecha = DateTime.UtcNow;
    }
}
