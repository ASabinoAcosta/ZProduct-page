using Xunit;
using ZProduct.Domain.Catalogo;
using ZProduct.Domain.Ventas;

namespace ZProduct.UnitTests.Dominio;

public class ReglasOperacionesTests
{
    [Fact]
    public void Producto_EntradaInventario_AumentaExistencia()
    {
        var producto = CrearProducto();
        producto.RegistrarEntrada(10m);
        Assert.Equal(10m, producto.Existencia);
    }

    [Fact]
    public void Producto_SalidaInventario_ReduceExistencia()
    {
        var producto = CrearProducto();
        producto.RegistrarEntrada(10m);
        producto.RegistrarSalida(3.5m);
        Assert.Equal(6.5m, producto.Existencia);
    }

    [Fact]
    public void Producto_SalidaMayorQueExistencia_NoPermiteStockNegativo()
    {
        var producto = CrearProducto();
        producto.RegistrarEntrada(2m);
        Assert.Throws<InvalidOperationException>(() => producto.RegistrarSalida(3m));
        Assert.Equal(2m, producto.Existencia);
    }

    [Fact]
    public void Producto_MovimientoConCantidadCero_EsRechazado()
    {
        var producto = CrearProducto();
        Assert.Throws<ArgumentOutOfRangeException>(() => producto.RegistrarEntrada(0m));
    }

    [Fact]
    public void PagoEfectivo_CalculaCambioCorrecto()
    {
        var pago = new PagoVenta("EFECTIVO", 75.50m, 100m, 24.50m, null, 1);
        Assert.Equal(75.50m, pago.Monto);
        Assert.Equal(100m, pago.MontoRecibido!.Value);
        Assert.Equal(24.50m, pago.Cambio!.Value);
    }

    [Fact]
    public void PagoEfectivo_ConCambioIncorrecto_EsRechazado()
    {
        Assert.Throws<ArgumentException>(() =>
            new PagoVenta("EFECTIVO", 75.50m, 100m, 20m, null, 1));
    }

    [Fact]
    public void PagoNoEfectivo_NoAlmacenaCambioNiMontoRecibido()
    {
        var pago = new PagoVenta("TARJETA", 75.50m, 100m, 24.50m, "OP-123", 1);
        Assert.Null(pago.MontoRecibido);
        Assert.Null(pago.Cambio);
    }

    [Fact]
    public void DetalleVenta_RechazaCantidadCero()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DetalleVenta(1, 0m, 20m, 0m, 0m, 0m));
    }

    private static Producto CrearProducto() =>
        new("SKU-TEST", "Producto de prueba", 1, 10m, 20m, 0m);
}
