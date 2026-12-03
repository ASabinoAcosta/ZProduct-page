using Xunit;
using ZProduct.Domain.CuentasPorCobrar;
using ZProduct.Domain.Ventas;

namespace ZProduct.UnitTests.Dominio;

public class ReglasAnulacionVentaTests
{
    [Fact]
    public void Venta_Anular_ConservaMotivoUsuarioYFecha()
    {
        var venta = new Venta("V-ANU-0001", 3, 120m, 0m, 0m, 120m);
        venta.Anular("Venta duplicada", 1);

        Assert.Equal("ANULADA", venta.Estado);
        Assert.Equal("Venta duplicada", venta.MotivoAnulacion);
        Assert.Equal(1L, venta.AnuladaPor);
        Assert.NotNull(venta.AnuladaAt);
    }

    [Fact]
    public void Venta_NoPermiteAnularDosVeces()
    {
        var venta = new Venta("V-ANU-0002", 3, 120m, 0m, 0m, 120m);
        venta.Anular("Error de captura", 1);

        Assert.Throws<InvalidOperationException>(() => venta.Anular("Segundo intento", 1));
    }

    [Fact]
    public void Venta_AnularExigeMotivoYUsuario()
    {
        var venta = new Venta("V-ANU-0003", 3, 120m, 0m, 0m, 120m);
        Assert.Throws<ArgumentException>(() => venta.Anular(" ", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => venta.Anular("Motivo válido", 0));
        Assert.Equal("COMPLETADA", venta.Estado);
    }

    [Fact]
    public void CuentaPorCobrar_Anular_CancelaSaldoPendienteSinBorrarMontoOriginal()
    {
        var cuenta = new CuentaPorCobrar(2, 9, 500m, null);
        cuenta.AplicarAbono(125m);
        cuenta.Anular();

        Assert.Equal("ANULADA", cuenta.Estado);
        Assert.Equal(0m, cuenta.SaldoPendiente);
        Assert.Equal(500m, cuenta.MontoOriginal);
    }

    [Fact]
    public void CuentaPorCobrar_PagadaPuedeAnularseParaDevolverLosAbonos()
    {
        var cuenta = new CuentaPorCobrar(2, 10, 200m, null);
        cuenta.AplicarAbono(200m);
        Assert.Equal("PAGADA", cuenta.Estado);

        cuenta.Anular();

        Assert.Equal("ANULADA", cuenta.Estado);
        Assert.Equal(0m, cuenta.SaldoPendiente);
    }

    [Fact]
    public void CuentaPorCobrar_NoPermiteAnularDosVeces()
    {
        var cuenta = new CuentaPorCobrar(2, 11, 200m, null);
        cuenta.Anular();
        Assert.Throws<InvalidOperationException>(() => cuenta.Anular());
    }

    [Fact]
    public void Abono_Anular_MantieneImporteYMarcaEstadoAnulado()
    {
        var abono = new Abono(4, 75m, "EFECTIVO", null, 2);
        abono.Anular();

        Assert.Equal("ANULADO", abono.Estado);
        Assert.Equal(75m, abono.Monto);
    }

    [Fact]
    public void Abono_NoPermiteAnularDosVeces()
    {
        var abono = new Abono(4, 75m, "EFECTIVO", null, 2);
        abono.Anular();
        Assert.Throws<InvalidOperationException>(() => abono.Anular());
    }

    [Fact]
    public void Reembolso_AceptaOrigenDePagoContado()
    {
        var reembolso = new Reembolso(ventaId: 8, pagoVentaId: 15, abonoId: null,
            monto: 90m, metodoReembolso: "EFECTIVO", motivo: "Venta anulada", usuarioId: 1);

        Assert.Equal(8L, reembolso.VentaId);
        Assert.Equal(15L, reembolso.PagoVentaId);
        Assert.Null(reembolso.AbonoId);
        Assert.Equal(90m, reembolso.Monto);
    }

    [Fact]
    public void Reembolso_AceptaOrigenDeAbonoCredito()
    {
        var reembolso = new Reembolso(ventaId: 8, pagoVentaId: null, abonoId: 22,
            monto: 40m, metodoReembolso: "TARJETA", motivo: "Venta anulada", usuarioId: 1);

        Assert.Equal(22L, reembolso.AbonoId);
        Assert.Null(reembolso.PagoVentaId);
    }

    [Fact]
    public void Reembolso_ExigeUnSoloOrigen()
    {
        Assert.Throws<ArgumentException>(() => new Reembolso(8, null, null,
            10m, "EFECTIVO", "Motivo", 1));
        Assert.Throws<ArgumentException>(() => new Reembolso(8, 15, 22,
            10m, "EFECTIVO", "Motivo", 1));
    }

    [Fact]
    public void Reembolso_RechazaMontoMetodoYMotivoInvalidos()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Reembolso(8, 15, null,
            0m, "EFECTIVO", "Motivo", 1));
        Assert.Throws<ArgumentException>(() => new Reembolso(8, 15, null,
            10m, "CHEQUE", "Motivo", 1));
        Assert.Throws<ArgumentException>(() => new Reembolso(8, 15, null,
            10m, "EFECTIVO", " ", 1));
    }
}
