using ZProduct.Domain.Catalogo;

namespace ZProduct.Domain.Inventario;

/// <summary>Movimiento append-only de inventario (tabla pos.movimientos_inventario).</summary>
public class MovimientoInventario
{
    public long Id { get; private set; }
    public long ProductoId { get; private set; }
    public Producto? Producto { get; private set; }
    public string Tipo { get; private set; } = string.Empty;
    public decimal Cantidad { get; private set; }
    public string Motivo { get; private set; } = string.Empty;
    public string? ReferenciaTipo { get; private set; }
    public long? ReferenciaId { get; private set; }
    public long UsuarioId { get; private set; }
    public DateTime Fecha { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private MovimientoInventario() { }

    public MovimientoInventario(long productoId, string tipo, decimal cantidad, string motivo,
        string? referenciaTipo, long? referenciaId, long usuarioId)
    {
        tipo = (tipo ?? string.Empty).Trim().ToUpperInvariant();
        if (productoId <= 0 || usuarioId <= 0) throw new ArgumentOutOfRangeException(nameof(productoId));
        if (tipo is not ("ENTRADA" or "SALIDA" or "AJUSTE")) throw new ArgumentException("Tipo de movimiento no válido.", nameof(tipo));
        if (cantidad <= 0 || cantidad > 999999999.999m || decimal.Round(cantidad, 3) != cantidad)
            throw new ArgumentOutOfRangeException(nameof(cantidad));
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);
        motivo = motivo.Trim();
        if (motivo.Length > 255) throw new ArgumentOutOfRangeException(nameof(motivo));
        referenciaTipo = string.IsNullOrWhiteSpace(referenciaTipo) ? null : referenciaTipo.Trim().ToUpperInvariant();
        if (referenciaTipo?.Length > 20) throw new ArgumentOutOfRangeException(nameof(referenciaTipo));

        ProductoId = productoId;
        Tipo = tipo;
        Cantidad = cantidad;
        Motivo = motivo;
        ReferenciaTipo = referenciaTipo;
        ReferenciaId = referenciaId;
        UsuarioId = usuarioId;
        Fecha = DateTime.UtcNow;
    }
}
