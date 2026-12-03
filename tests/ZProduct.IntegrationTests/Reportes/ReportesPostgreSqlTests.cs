using Microsoft.EntityFrameworkCore;
using ZProduct.Application.Reportes;
using ZProduct.Infrastructure.Auditoria;
using ZProduct.Infrastructure.Operaciones;
using ZProduct.Application.Auditoria;
using ZProduct.Application.Operaciones;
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
        var fabrica = new FabricaContextosReportes(opciones);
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
    public async Task HistorialVentas_AceptaFiltrosRF14YSeEjecutaEnPostgreSql()
    {
        await using var contexto = ConfiguracionDePruebas.CrearContexto();
        var administradorId = await contexto.Usuarios.AsNoTracking()
            .Where(u => u.Activo && u.Rol != null && u.Rol.Nombre == NombresDeRol.Administrador)
            .Select(u => (long?)u.Id)
            .FirstOrDefaultAsync();

        Assert.True(administradorId.HasValue, "Se requiere un Administrador activo.");
        var opciones = new DbContextOptionsBuilder<PosDbContext>()
            .UseNpgsql(ConfiguracionDePruebas.ObtenerCadenaDeConexion())
            .Options;
        var servicio = new OperacionesService(new FabricaContextosReportes(opciones));
        var filtro = new FiltroHistorialVentas(
            new DateOnly(2000, 1, 1), new DateOnly(2099, 12, 31),
            Numero: "V-", Cliente: "cliente-prueba", Cajero: "cajero-prueba",
            Modalidad: "CONTADO", MetodoPago: "EFECTIVO");

        var resultado = await servicio.ListarVentasAsync(administradorId.Value, filtro);
        Assert.NotNull(resultado);
    }

    [Fact]
    public async Task Auditoria_ListaRegistrosParaAdministradorActivo()
    {
        await using var contexto = ConfiguracionDePruebas.CrearContexto();
        var administradorId = await contexto.Usuarios.AsNoTracking()
            .Where(u => u.Activo && u.Rol != null && u.Rol.Nombre == NombresDeRol.Administrador)
            .Select(u => (long?)u.Id)
            .FirstOrDefaultAsync();

        Assert.True(administradorId.HasValue, "Se requiere un Administrador activo.");
        var opciones = new DbContextOptionsBuilder<PosDbContext>()
            .UseNpgsql(ConfiguracionDePruebas.ObtenerCadenaDeConexion())
            .Options;
        var servicio = new AuditoriaService(new FabricaContextosReportes(opciones));

        var resultado = await servicio.ListarAsync(administradorId.Value, null, null, null, 1);
        Assert.NotNull(resultado);
        Assert.Equal(1, resultado.Pagina);
        Assert.Equal(50, resultado.Tamano);
    }

    [Fact]
    public async Task ConsultasDeReportes_RechazanUnUsuarioQueNoSeaAdministrador()
    {
        var opciones = new DbContextOptionsBuilder<PosDbContext>()
            .UseNpgsql(ConfiguracionDePruebas.ObtenerCadenaDeConexion())
            .Options;
        var fabrica = new FabricaContextosReportes(opciones);
        var servicio = new ReportesService(fabrica);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            servicio.ListarProductosAsync(0));
    }

    /// <summary>
    /// Fábrica de prueba sin pooling: no posee recursos propios que disponer.
    /// Cada contexto es creado y dispuesto por el servicio que lo consume.
    /// </summary>
    private sealed class FabricaContextosReportes(DbContextOptions<PosDbContext> opciones)
        : IDbContextFactory<PosDbContext>
    {
        public PosDbContext CreateDbContext() => new(opciones);

        public Task<PosDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(CreateDbContext());
        }
    }
}
