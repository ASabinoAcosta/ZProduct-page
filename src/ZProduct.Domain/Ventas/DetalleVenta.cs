using ZProduct.Domain.Catalogo;

namespace ZProduct.Domain.Ventas;

/// <summary>Snapshot de precio y cantidad de una línea de venta.</summary>
public class DetalleVenta
{
    public long Id { get; private set; }
    public long VentaId { get; private set; }
    public long ProductoId { get; private set; }
    public Producto? Producto { get; private set; }
    public decimal Cantidad { get; private set; }
    public decimal PrecioUnitario { get; private set; }
    public decimal DescuentoLinea { get; private set; }
    public decimal ImpuestoMonto { get; private set; }
    public decimal ImporteLinea { get; private set; }

    private DetalleVenta() { }

    public DetalleVenta(long productoId, decimal cantidad, decimal precioUnitario,
        decimal descuentoLinea, decimal impuestoMonto, decimal importeLinea)
    {
        if (productoId <= 0) throw new ArgumentOutOfRangeException(nameof(productoId));
        if (cantidad <= 0 || cantidad > 999999999.999m || decimal.Round(cantidad, 3) != cantidad)
            throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser positiva y admitir hasta tres decimales.");
        ValidarDinero(precioUnitario, nameof(precioUnitario));
        ValidarDinero(descuentoLinea, nameof(descuentoLinea));
        ValidarDinero(impuestoMonto, nameof(impuestoMonto));
        ValidarDinero(importeLinea, nameof(importeLinea));

        ProductoId = productoId;
        Cantidad = cantidad;
        PrecioUnitario = precioUnitario;
        DescuentoLinea = descuentoLinea;
        ImpuestoMonto = impuestoMonto;
        ImporteLinea = importeLinea;
    }

    private static void ValidarDinero(decimal valor, string nombre)
    {
        if (valor < 0 || valor > 9999999999.99m || decimal.Round(valor, 2) != valor)
            throw new ArgumentOutOfRangeException(nombre, "El importe debe ser no negativo y admitir hasta dos decimales.");
    }
}
