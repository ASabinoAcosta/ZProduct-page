using Xunit;
using ZProduct.Domain.Catalogo;

namespace ZProduct.UnitTests.Dominio;

public class ReglasDeProductoTests
{
    [Fact]
    public void Producto_ConPrecioNegativo_LanzaExcepcion()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            new Producto(sku: "SKU-001", nombre: "Taza", categoriaId: 1,
                         costo: 10m, precio: -1m, stockMinimo: 0m);
        });
    }

    [Fact]
    public void Producto_ConSkuVacio_LanzaExcepcion()
    {
        Assert.Throws<ArgumentException>(() =>
        {
            new Producto(sku: "   ", nombre: "Taza", categoriaId: 1,
                         costo: 10m, precio: 20m, stockMinimo: 0m);
        });
    }

    [Fact]
    public void Producto_Nuevo_ComienzaSinExistencias_Y_Activo()
    {
        var producto = new Producto(sku: "SKU-001", nombre: "Taza", categoriaId: 1,
                                    costo: 10m, precio: 20m, stockMinimo: 2m);

        Assert.Equal(0m, producto.Existencia);
        Assert.True(producto.Activo);
    }
    [Fact]
    public void Producto_AlActualizar_NoModificaLaExistencia()
    {
        var producto = new Producto("SKU-001", "Taza", 1, 10m, 20m, 2m);
        producto.Actualizar("SKU-001", "Taza grande", 1, 11m, 22m, 3m, "Nueva descripción");
        Assert.Equal(0m, producto.Existencia);
        Assert.Equal("Taza grande", producto.Nombre);
        Assert.Equal(3m, producto.StockMinimo);
    }

    [Fact]
    public void Producto_StockMinimo_AdmiteComoMaximoTresDecimales()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Producto("SKU-002", "Arroz", 1, 10m, 20m, 1.2345m));
    }

    [Fact]
    public void Producto_NoPermitePreciosNegativosAlActualizar()
    {
        var producto = new Producto("SKU-003", "Azúcar", 1, 10m, 20m, 0m);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            producto.Actualizar("SKU-003", "Azúcar", 1, 10m, -1m, 0m, null));
    }

}
