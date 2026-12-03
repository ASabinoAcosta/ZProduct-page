using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using ZProduct.Application.Reportes;
using ZProduct.Domain.Seguridad;
using ZProduct.Infrastructure.Persistencia;
using ZProduct.Infrastructure.Reportes;
using ZProduct.IntegrationTests.Infraestructura;
using Xunit;

namespace ZProduct.IntegrationTests.Reportes;

/// <summary>Verifica que las consultas de reportes se traducen y ejecutan en PostgreSQL real.</summary>
public sealed class ReportesPostgreSqlTests
{
    [Fact]
    public async Task ConsultasDeReportes_SeEjecutanConElEsquemaExistente()
    {
        await using var contexto = ConfiguracionDePruebas.CrearContexto();
        var administradorId = await contexto.Usuarios.AsNoTracking()
            .Where(u => u.Activo && u.Rol != null && u.Rol.Nombre == NombresDeRol.Administrador)
            .Select(u => (long?)u.Id)
            .FirstOrDefaultAsync();

        Assert.True(administradorId.HasValue, "Se requiere al menos un Administrador activo para ejecutar la prueba.");

        var opciones = new DbContextOptionsBuilder<PosDbContext>()
            .UseNpgsql(ConfiguracionDePruebas.ObtenerCadenaDeConexion())
            .Options;
        using var fabrica = new PooledDbContextFactory<PosDbContext>(opciones);
        var servicio = new ReportesService(fabrica);
        var desde = new DateOnly(2000, 1, 1);
        var hasta = new DateOnly(2099, 12, 31);

        var cajeros = await servicio.ListarCajerosAsync(administradorId.Value);
        var productos = await servicio.ListarProductosAsync(administradorId.Value);
        var categorias = await servicio.ListarCategoriasAsync(administradorId.Value);
        var ventas = await servicio.ObtenerVentasAsync(administradorId.Value,
            new FiltroReporteVentas(desde, hasta));
        var inventario = await servicio.ObtenerInventarioAsync(administradorId.Value,
            new FiltroReporteInventario(desde, hasta));
        var cuentas = await servicio.ObtenerCuentasPorCobrarAsync(administradorId.Value,
            new FiltroReporteCuentas("TODAS"));
        var catalogo = await servicio.ObtenerProductosAsync(administradorId.Value,
            new FiltroReporteProductos(Estado: "TODOS"));

        Assert.NotNull(cajeros);
        Assert.NotNull(productos);
        Assert.NotNull(categorias);
        Assert.NotNull(ventas);
        Assert.NotNull(inventario);
        Assert.NotNull(cuentas);
        Assert.NotNull(catalogo);
    }

    [Fact]
    public async Task ConsultasDeReportes_RechazanUnUsuarioQueNoSeaAdministrador()
    {
        var opciones = new DbContextOptionsBuilder<PosDbContext>()
            .UseNpgsql(ConfiguracionDePruebas.ObtenerCadenaDeConexion())
            .Options;
        using var fabrica = new PooledDbContextFactory<PosDbContext>(opciones);
        var servicio = new ReportesService(fabrica);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            servicio.ListarProductosAsync(0));
    }
}
