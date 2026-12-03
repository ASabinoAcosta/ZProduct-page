using Xunit;
using ZProduct.Domain.CuentasPorCobrar;
using ZProduct.Domain.Comercial;
using ZProduct.Domain.Ventas;

namespace ZProduct.UnitTests.Dominio;

public class ReglasCreditoTests
{
    [Fact]
    public void VentaCredito_RequiereCliente()
    {
        Assert.Throws<ArgumentException>(() =>
            new Venta("V-TEST-01", 1, 100m, 0m, 0m, 100m, "CREDITO", null));
    }

    [Fact]
    public void VentaCredito_ConCliente_ConservaModalidadYCliente()
    {
        var venta = new Venta("V-TEST-02", 1, 100m, 0m, 0m, 100m, "CREDITO", 8);
        Assert.Equal("CREDITO", venta.Modalidad);
        Assert.Equal(8L, venta.ClienteId!.Value);
    }

    [Fact]
    public void CuentaPorCobrar_AbonoParcial_ReduceSaldoSinMarcarPagada()
    {
        var cuenta = new CuentaPorCobrar(1, 10, 500m, null);
        cuenta.AplicarAbono(150m);
        Assert.Equal(350m, cuenta.SaldoPendiente);
        Assert.Equal("PENDIENTE", cuenta.Estado);
    }

    [Fact]
    public void CuentaPorCobrar_AbonoCompleto_MarcaCuentaPagada()
    {
        var cuenta = new CuentaPorCobrar(1, 10, 500m, null);
        cuenta.AplicarAbono(500m);
        Assert.Equal(0m, cuenta.SaldoPendiente);
        Assert.Equal("PAGADA", cuenta.Estado);
    }

    [Fact]
    public void CuentaPorCobrar_NoPermiteAbonoMayorQueSaldo()
    {
        var cuenta = new CuentaPorCobrar(1, 10, 500m, null);
        Assert.Throws<ArgumentOutOfRangeException>(() => cuenta.AplicarAbono(500.01m));
        Assert.Equal(500m, cuenta.SaldoPendiente);
    }

    [Fact]
    public void CuentaPorCobrar_NoPermiteAbonosDespuesDePagada()
    {
        var cuenta = new CuentaPorCobrar(1, 10, 500m, null);
        cuenta.AplicarAbono(500m);
        Assert.Throws<InvalidOperationException>(() => cuenta.AplicarAbono(1m));
    }


    [Fact]
    public void Cliente_SinLimiteConfigurado_ConservaNull()
    {
        var cliente = new Cliente("Cliente de prueba", null, null, null, null);
        Assert.Null(cliente.LimiteCredito);
    }

    [Fact]
    public void Cliente_RechazaLimiteCreditoNegativo()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Cliente("Cliente de prueba", null, null, null, -1m));
    }

    [Fact]
    public void Cliente_RechazaLimiteCreditoConMasDeDosDecimales()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Cliente("Cliente de prueba", null, null, null, 100.001m));
    }

    [Fact]
    public void CuentaPorCobrar_ConservaFechaVencimientoOpcional()
    {
        var vencimiento = new DateOnly(2027, 1, 15);
        var cuenta = new CuentaPorCobrar(1, 10, 500m, vencimiento);
        Assert.Equal(vencimiento, cuenta.FechaVencimiento);
    }

    [Fact]
    public void Abono_RechazaMetodoPagoNoValido()
    {
        Assert.Throws<ArgumentException>(() => new Abono(1, 25m, "CHEQUE", null, 1));
    }
}
