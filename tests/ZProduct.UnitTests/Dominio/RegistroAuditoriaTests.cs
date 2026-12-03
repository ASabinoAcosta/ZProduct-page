using System.Text.Json;
using Xunit;
using ZProduct.Domain.Auditoria;

namespace ZProduct.UnitTests.Dominio;

public class RegistroAuditoriaTests
{
    [Fact]
    public void RegistroAuditoria_ConservaLosDatosAntesYDespuesSinValoresSecretosImplicitos()
    {
        const string antes = "{\"Precio\":10.00,\"Activo\":true}";
        const string despues = "{\"Precio\":12.00,\"Activo\":true}";

        var registro = new RegistroAuditoria(7, "PRODUCTO_ACTUALIZADO", "PRODUCTO", 19, despues, antes);

        Assert.Equal(7, registro.UsuarioId);
        Assert.Equal("PRODUCTO_ACTUALIZADO", registro.Accion);
        Assert.Equal(19, registro.EntidadId);
        Assert.Equal(10.00m, registro.DatosAntes!.RootElement.GetProperty("Precio").GetDecimal());
        Assert.Equal(12.00m, registro.DatosDespues!.RootElement.GetProperty("Precio").GetDecimal());
        Assert.DoesNotContain("password", registro.DatosDespues.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RegistroAuditoria_RechazaUsuarioInvalido()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new RegistroAuditoria(0, "PRODUCTO_CREADO", "PRODUCTO", 1, "{}"));
    }
}
