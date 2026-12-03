namespace ZProduct.Domain.Ventas;

/// <summary>Pago capturado en el momento de una venta al contado.</summary>
public class PagoVenta
{
    private static readonly HashSet<string> MetodosPermitidos = new(StringComparer.Ordinal) { "EFECTIVO", "TARJETA", "TRANSFERENCIA", "OTRO" };

    public long Id { get; private set; }
    public long VentaId { get; private set; }
    public string MetodoPago { get; private set; } = string.Empty;
    public decimal Monto { get; private set; }
    public decimal? MontoRecibido { get; private set; }
    public decimal? Cambio { get; private set; }
    public string? Referencia { get; private set; }
    public long UsuarioId { get; private set; }
    public DateTime Fecha { get; private set; }

    private PagoVenta() { }

    public PagoVenta(string metodoPago, decimal monto, decimal? montoRecibido,
        decimal? cambio, string? referencia, long usuarioId)
    {
        metodoPago = (metodoPago ?? string.Empty).Trim().ToUpperInvariant();
        if (!MetodosPermitidos.Contains(metodoPago)) throw new ArgumentException("Método de pago no válido.", nameof(metodoPago));
        ValidarDinero(monto, nameof(monto));
        if (monto <= 0) throw new ArgumentOutOfRangeException(nameof(monto));
        if (usuarioId <= 0) throw new ArgumentOutOfRangeException(nameof(usuarioId));
        referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        if (referencia?.Length > 100) throw new ArgumentOutOfRangeException(nameof(referencia));

        if (metodoPago == "EFECTIVO")
        {
            if (!montoRecibido.HasValue || !cambio.HasValue || montoRecibido.Value < monto ||
                decimal.Round(montoRecibido.Value, 2) != montoRecibido.Value ||
                decimal.Round(cambio.Value, 2) != cambio.Value || cambio.Value != montoRecibido.Value - monto)
                throw new ArgumentException("El efectivo recibido debe cubrir el total y el cambio debe ser correcto.");
        }
        else
        {
            montoRecibido = null;
            cambio = null;
        }

        MetodoPago = metodoPago;
        Monto = monto;
        MontoRecibido = montoRecibido;
        Cambio = cambio;
        Referencia = referencia;
        UsuarioId = usuarioId;
        Fecha = DateTime.UtcNow;
    }

    private static void ValidarDinero(decimal valor, string nombre)
    {
        if (valor < 0 || valor > 9999999999.99m || decimal.Round(valor, 2) != valor)
            throw new ArgumentOutOfRangeException(nombre, "El importe debe admitir hasta dos decimales.");
    }
}
