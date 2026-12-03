namespace ZProduct.Domain.Ventas;

/// <summary>Encabezado de una venta (tabla pos.ventas).</summary>
public class Venta
{
    public long Id { get; private set; }
    public string Numero { get; private set; } = string.Empty;
    public DateTime FechaHora { get; private set; }
    public long CajeroId { get; private set; }
    public long? ClienteId { get; private set; }
    public long? TurnoId { get; private set; }
    public string Modalidad { get; private set; } = "CONTADO";
    public decimal Subtotal { get; private set; }
    public decimal DescuentoTotal { get; private set; }
    public decimal ImpuestoTotal { get; private set; }
    public decimal Total { get; private set; }
    public string Estado { get; private set; } = "COMPLETADA";
    public string? MotivoAnulacion { get; private set; }
    public long? AnuladaPor { get; private set; }
    public DateTime? AnuladaAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public ICollection<DetalleVenta> Detalles { get; private set; } = new List<DetalleVenta>();
    public ICollection<PagoVenta> Pagos { get; private set; } = new List<PagoVenta>();

    private Venta() { }

    public Venta(string numero, long cajeroId, decimal subtotal, decimal descuentoTotal,
        decimal impuestoTotal, decimal total)
        : this(numero, cajeroId, subtotal, descuentoTotal, impuestoTotal, total, "CONTADO", null)
    {
    }

    public Venta(string numero, long cajeroId, decimal subtotal, decimal descuentoTotal,
        decimal impuestoTotal, decimal total, string modalidad, long? clienteId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(numero);
        if (numero.Trim().Length > 20) throw new ArgumentOutOfRangeException(nameof(numero));
        if (cajeroId <= 0) throw new ArgumentOutOfRangeException(nameof(cajeroId));
        modalidad = (modalidad ?? string.Empty).Trim().ToUpperInvariant();
        if (modalidad is not ("CONTADO" or "CREDITO"))
            throw new ArgumentException("Modalidad de venta no válida.", nameof(modalidad));
        if (modalidad == "CREDITO" && (!clienteId.HasValue || clienteId.Value <= 0))
            throw new ArgumentException("Una venta a crédito requiere un cliente.", nameof(clienteId));
        if (clienteId.HasValue && clienteId.Value <= 0) throw new ArgumentOutOfRangeException(nameof(clienteId));
        ValidarImporte(subtotal, nameof(subtotal));
        ValidarImporte(descuentoTotal, nameof(descuentoTotal));
        ValidarImporte(impuestoTotal, nameof(impuestoTotal));
        ValidarImporte(total, nameof(total));
        if (total <= 0) throw new ArgumentOutOfRangeException(nameof(total), "El total debe ser mayor que cero.");

        Numero = numero.Trim();
        CajeroId = cajeroId;
        ClienteId = clienteId;
        FechaHora = DateTime.UtcNow;
        Modalidad = modalidad;
        Subtotal = subtotal;
        DescuentoTotal = descuentoTotal;
        ImpuestoTotal = impuestoTotal;
        Total = total;
        Estado = "COMPLETADA";
    }

    /// <summary>
    /// Anula la venta sin eliminarla. La operación financiera y la restitución de inventario
    /// deben ejecutarse en la misma transacción de persistencia.
    /// </summary>
    public void Anular(string motivo, long anuladaPor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);
        motivo = motivo.Trim();
        if (motivo.Length > 255) throw new ArgumentOutOfRangeException(nameof(motivo));
        if (anuladaPor <= 0) throw new ArgumentOutOfRangeException(nameof(anuladaPor));
        if (Estado != "COMPLETADA")
            throw new InvalidOperationException("Solo se pueden anular ventas completadas.");

        Estado = "ANULADA";
        MotivoAnulacion = motivo;
        AnuladaPor = anuladaPor;
        AnuladaAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    private static void ValidarImporte(decimal valor, string nombre)
    {
        if (valor < 0 || valor > 9999999999.99m || decimal.Round(valor, 2) != valor)
            throw new ArgumentOutOfRangeException(nombre, "El importe debe ser no negativo y admitir hasta dos decimales.");
    }
}
