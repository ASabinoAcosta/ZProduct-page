using Microsoft.EntityFrameworkCore;
using ZProduct.Application.Reportes;
using ZProduct.Domain.Seguridad;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Infrastructure.Reportes;

/// <summary>
/// Consultas de reportes. Todas las operaciones verifican el rol en el servidor;
/// la protección visual de la página no es el único control de acceso.
/// </summary>
public sealed class ReportesService(IDbContextFactory<PosDbContext> contextFactory) : IReportesService
{
    private const string EstadoCompletada = "COMPLETADA";
    private const string EstadoPendiente = "PENDIENTE";

    public async Task<IReadOnlyList<OpcionReporte>> ListarCajerosAsync(
        long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await VerificarAdministradorAsync(db, usuarioActualId, cancellationToken);

        return await (from venta in db.Ventas.AsNoTracking()
                      join usuario in db.Usuarios.AsNoTracking() on venta.CajeroId equals usuario.Id
                      select new { usuario.Id, usuario.Nombre })
            .Distinct()
            .OrderBy(x => x.Nombre)
            .Select(x => new OpcionReporte(x.Id, x.Nombre))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OpcionReporte>> ListarProductosAsync(
        long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await VerificarAdministradorAsync(db, usuarioActualId, cancellationToken);

        return await db.Productos.AsNoTracking()
            .OrderBy(p => p.Nombre)
            .Select(p => new OpcionReporte(p.Id, p.Sku + " · " + p.Nombre))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OpcionReporte>> ListarCategoriasAsync(
        long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await VerificarAdministradorAsync(db, usuarioActualId, cancellationToken);

        return await db.Categorias.AsNoTracking()
            .OrderBy(c => c.Nombre)
            .Select(c => new OpcionReporte(c.Id, c.Nombre))
            .ToListAsync(cancellationToken);
    }

    public async Task<ReporteVentasResultado> ObtenerVentasAsync(
        long usuarioActualId, FiltroReporteVentas filtro, CancellationToken cancellationToken = default)
    {
        ValidarRango(filtro.Desde, filtro.Hasta);
        var (desdeUtc, hastaUtc) = ObtenerRangoUtc(filtro.Desde, filtro.Hasta);
        var modalidad = (filtro.Modalidad ?? "TODAS").Trim().ToUpperInvariant();
        if (modalidad is not ("TODAS" or "CONTADO" or "CREDITO"))
            throw new ArgumentException("La modalidad del reporte no es válida.", nameof(filtro));

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await VerificarAdministradorAsync(db, usuarioActualId, cancellationToken);

        var ventas = db.Ventas.AsNoTracking()
            .Where(v => v.Estado == EstadoCompletada && v.FechaHora >= desdeUtc && v.FechaHora < hastaUtc);
        if (filtro.CajeroId.HasValue)
            ventas = ventas.Where(v => v.CajeroId == filtro.CajeroId.Value);
        if (filtro.ProductoId.HasValue)
            ventas = ventas.Where(v => v.Detalles.Any(d => d.ProductoId == filtro.ProductoId.Value));
        if (modalidad != "TODAS")
            ventas = ventas.Where(v => v.Modalidad == modalidad);

        var cantidadVentas = await ventas.CountAsync(cancellationToken);
        var importeTotal = await ventas.Select(v => (decimal?)v.Total).SumAsync(cancellationToken) ?? 0m;
        var ticketPromedio = cantidadVentas == 0 ? 0m : decimal.Round(importeTotal / cantidadVentas, 2, MidpointRounding.AwayFromZero);

        var porCajero = await (
            from venta in ventas
            join usuario in db.Usuarios.AsNoTracking() on venta.CajeroId equals usuario.Id
            group venta by new { venta.CajeroId, usuario.Nombre } into grupo
            orderby grupo.Sum(v => v.Total) descending
            select new ReporteVentasPorCajero(
                grupo.Key.CajeroId, grupo.Key.Nombre, grupo.Count(), grupo.Sum(v => v.Total)))
            .ToListAsync(cancellationToken);

        // Ordenar por la agregación antes de proyectar al record evita que EF Core
        // intente traducir el acceso posterior a la propiedad Importe del DTO.
        // Tanto el agrupamiento como el ordenamiento permanecen en PostgreSQL.
        var porModalidad = await ventas
            .GroupBy(v => v.Modalidad)
            .OrderByDescending(grupo => grupo.Sum(v => v.Total))
            .Select(grupo => new ReporteVentasPorModalidad(
                grupo.Key, grupo.Count(), grupo.Sum(v => v.Total)))
            .ToListAsync(cancellationToken);

        var detalleQuery =
            from detalle in db.DetallesVenta.AsNoTracking()
            join venta in ventas on detalle.VentaId equals venta.Id
            join producto in db.Productos.AsNoTracking() on detalle.ProductoId equals producto.Id
            where !filtro.ProductoId.HasValue || detalle.ProductoId == filtro.ProductoId.Value
            group new { detalle, producto } by new
            {
                detalle.ProductoId,
                producto.Sku,
                producto.Nombre
            } into grupo
            orderby grupo.Sum(x => x.detalle.ImporteLinea) descending
            select new ReporteVentasPorProducto(
                grupo.Key.ProductoId,
                grupo.Key.Sku,
                grupo.Key.Nombre,
                grupo.Sum(x => x.detalle.Cantidad),
                grupo.Sum(x => x.detalle.ImporteLinea));

        var porProducto = await detalleQuery.Take(100).ToListAsync(cancellationToken);
        // No se suman cantidades de productos distintos: el catálogo aún no define
        // unidades homogéneas (unidad, libra, litro, etc.). Se informa el número
        // de partidas de venta y las cantidades permanecen desglosadas por producto.
        var lineasVendidas = await (
            from detalle in db.DetallesVenta.AsNoTracking()
            join venta in ventas on detalle.VentaId equals venta.Id
            where !filtro.ProductoId.HasValue || detalle.ProductoId == filtro.ProductoId.Value
            select detalle.Id)
            .CountAsync(cancellationToken);

        return new ReporteVentasResultado(
            cantidadVentas, importeTotal, ticketPromedio, lineasVendidas,
            porCajero, porModalidad, porProducto);
    }

    public async Task<ReporteInventarioResultado> ObtenerInventarioAsync(
        long usuarioActualId, FiltroReporteInventario filtro, CancellationToken cancellationToken = default)
    {
        ValidarRango(filtro.Desde, filtro.Hasta);
        var (desdeUtc, hastaUtc) = ObtenerRangoUtc(filtro.Desde, filtro.Hasta);

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await VerificarAdministradorAsync(db, usuarioActualId, cancellationToken);

        var productosQuery = db.Productos.AsNoTracking().Where(p => p.Activo);
        if (filtro.ProductoId.HasValue)
            productosQuery = productosQuery.Where(p => p.Id == filtro.ProductoId.Value);

        // Los indicadores se calculan sobre todo el catálogo activo. La tabla visual
        // se limita a 1,000 filas para mantener ágil la página.
        var productosActivos = await productosQuery.CountAsync(cancellationToken);
        var productosBajoMinimo = await productosQuery.CountAsync(
            p => p.Existencia <= p.StockMinimo, cancellationToken);

        var productos = await (
            from producto in productosQuery
            join categoria in db.Categorias.AsNoTracking() on producto.CategoriaId equals categoria.Id
            orderby producto.Nombre
            select new ReporteProductoInventario(
                producto.Id, producto.Sku, producto.Nombre, categoria.Nombre,
                producto.Existencia, producto.StockMinimo, producto.Existencia <= producto.StockMinimo))
            .Take(1000)
            .ToListAsync(cancellationToken);

        var movimientos = await (
            from movimiento in db.MovimientosInventario.AsNoTracking()
            join producto in db.Productos.AsNoTracking() on movimiento.ProductoId equals producto.Id
            join usuario in db.Usuarios.AsNoTracking() on movimiento.UsuarioId equals usuario.Id
            where movimiento.Fecha >= desdeUtc && movimiento.Fecha < hastaUtc &&
                  (!filtro.ProductoId.HasValue || movimiento.ProductoId == filtro.ProductoId.Value)
            orderby movimiento.Fecha descending
            select new ReporteMovimientoInventario(
                movimiento.Fecha, producto.Sku, producto.Nombre, movimiento.Tipo,
                movimiento.Cantidad, movimiento.Motivo, usuario.Nombre,
                movimiento.ReferenciaTipo, movimiento.ProductoId))
            .Take(500)
            .ToListAsync(cancellationToken);

        return new ReporteInventarioResultado(
            productosActivos,
            productosBajoMinimo,
            productos,
            movimientos);
    }

    public async Task<ReporteCuentasResultado> ObtenerCuentasPorCobrarAsync(
        long usuarioActualId, FiltroReporteCuentas filtro, CancellationToken cancellationToken = default)
    {
        var estado = (filtro.Estado ?? "PENDIENTE").Trim().ToUpperInvariant();
        if (estado is not ("PENDIENTE" or "PAGADA" or "ANULADA" or "TODAS"))
            throw new ArgumentException("El estado de las cuentas no es válido.", nameof(filtro));

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await VerificarAdministradorAsync(db, usuarioActualId, cancellationToken);

        var query =
            from cuenta in db.CuentasPorCobrar.AsNoTracking()
            join cliente in db.Clientes.AsNoTracking() on cuenta.ClienteId equals cliente.Id
            join venta in db.Ventas.AsNoTracking() on cuenta.VentaId equals venta.Id
            select new
            {
                cuenta.Id,
                ClienteId = cliente.Id,
                Cliente = cliente.Nombre,
                venta.Numero,
                cuenta.FechaCreacion,
                cuenta.FechaVencimiento,
                cuenta.MontoOriginal,
                cuenta.SaldoPendiente,
                cuenta.Estado,
                Abonado = db.Abonos.AsNoTracking()
                    .Where(a => a.CuentaPorCobrarId == cuenta.Id && a.Estado == "ACTIVO")
                    .Select(a => (decimal?)a.Monto)
                    .Sum() ?? 0m
            };

        if (estado != "TODAS")
            query = query.Where(c => c.Estado == estado);
        if (!string.IsNullOrWhiteSpace(filtro.Busqueda))
        {
            var termino = filtro.Busqueda.Trim();
            query = query.Where(c => EF.Functions.ILike(c.Cliente, $"%{termino}%") ||
                                     EF.Functions.ILike(c.Numero, $"%{termino}%"));
        }

        // El volumen de cuentas por cobrar de este MVP es manejable. Se obtiene
        // una sola consulta filtrada y se calculan los consolidados sobre el conjunto
        // completo en memoria; únicamente el detalle visual se limita a 1,000 filas.
        var datos = await query
            .OrderByDescending(c => c.Estado == EstadoPendiente)
            .ThenByDescending(c => c.SaldoPendiente)
            .ThenBy(c => c.Cliente)
            .ToListAsync(cancellationToken);

        var pendientes = datos.Where(c => c.Estado == EstadoPendiente).ToList();
        var cantidadCuentasPendientes = pendientes.Count;
        var saldoPendienteTotal = pendientes.Sum(c => c.SaldoPendiente);
        var abonosRegistrados = datos.Sum(c => c.Abonado);
        var porCliente = pendientes
            .GroupBy(c => new { c.ClienteId, c.Cliente })
            .Select(g => new ReporteCuentaCliente(
                g.Key.ClienteId, g.Key.Cliente, g.Count(),
                g.Sum(x => x.SaldoPendiente), g.Sum(x => x.Abonado)))
            .OrderByDescending(x => x.SaldoPendiente)
            .ToList();

        var hoy = ObtenerFechaLocal(DateTime.UtcNow);
        var cuentas = datos.Take(1000).Select(c =>
        {
            var fechaCreacionLocal = ObtenerFechaLocal(c.FechaCreacion);
            var diasAntiguedad = Math.Max(0, hoy.DayNumber - fechaCreacionLocal.DayNumber);
            var diasVencida = c.Estado == EstadoPendiente && c.FechaVencimiento.HasValue && c.FechaVencimiento.Value < hoy
                ? hoy.DayNumber - c.FechaVencimiento.Value.DayNumber
                : 0;
            return new ReporteCuentaDetalle(
                c.Id, c.ClienteId, c.Cliente, c.Numero, c.FechaCreacion,
                c.FechaVencimiento, c.MontoOriginal, c.SaldoPendiente, c.Abonado,
                c.Estado, diasAntiguedad, diasVencida);
        }).ToList();

        return new ReporteCuentasResultado(
            cantidadCuentasPendientes,
            saldoPendienteTotal,
            abonosRegistrados,
            porCliente,
            cuentas);
    }

    public async Task<ReporteProductosResultado> ObtenerProductosAsync(
        long usuarioActualId, FiltroReporteProductos filtro, CancellationToken cancellationToken = default)
    {
        var estado = (filtro.Estado ?? "ACTIVOS").Trim().ToUpperInvariant();
        if (estado is not ("ACTIVOS" or "INACTIVOS" or "TODOS"))
            throw new ArgumentException("El estado de los productos no es válido.", nameof(filtro));

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await VerificarAdministradorAsync(db, usuarioActualId, cancellationToken);

        var query =
            from producto in db.Productos.AsNoTracking()
            join categoria in db.Categorias.AsNoTracking() on producto.CategoriaId equals categoria.Id
            select new
            {
                producto.Id,
                producto.CategoriaId,
                producto.Sku,
                producto.Nombre,
                Categoria = categoria.Nombre,
                producto.Costo,
                producto.Precio,
                producto.Existencia,
                producto.StockMinimo,
                producto.Activo
            };

        if (estado == "ACTIVOS") query = query.Where(p => p.Activo);
        else if (estado == "INACTIVOS") query = query.Where(p => !p.Activo);
        if (filtro.CategoriaId.HasValue)
            query = query.Where(p => p.CategoriaId == filtro.CategoriaId.Value);
        if (!string.IsNullOrWhiteSpace(filtro.Busqueda))
        {
            var termino = filtro.Busqueda.Trim();
            query = query.Where(p => EF.Functions.ILike(p.Sku, $"%{termino}%") ||
                                     EF.Functions.ILike(p.Nombre, $"%{termino}%") ||
                                     EF.Functions.ILike(p.Categoria, $"%{termino}%"));
        }

        // Los indicadores no dependen del límite de filas de la tabla.
        var totalProductos = await query.CountAsync(cancellationToken);
        var productosActivos = await query.CountAsync(p => p.Activo, cancellationToken);
        var productosInactivos = await query.CountAsync(p => !p.Activo, cancellationToken);
        var productosBajoMinimo = await query.CountAsync(
            p => p.Activo && p.Existencia <= p.StockMinimo, cancellationToken);

        var productos = await query
            .OrderBy(p => p.Categoria)
            .ThenBy(p => p.Nombre)
            .Take(1000)
            .Select(p => new ReporteProductoCatalogo(
                p.Id, p.Sku, p.Nombre, p.Categoria, p.Costo, p.Precio,
                p.Existencia, p.StockMinimo, p.Activo, p.Existencia <= p.StockMinimo))
            .ToListAsync(cancellationToken);

        return new ReporteProductosResultado(
            totalProductos,
            productosActivos,
            productosInactivos,
            productosBajoMinimo,
            productos);
    }

    private static async Task VerificarAdministradorAsync(
        PosDbContext db, long usuarioActualId, CancellationToken cancellationToken)
    {
        var autorizado = usuarioActualId > 0 && await db.Usuarios.AsNoTracking()
            .AnyAsync(u => u.Id == usuarioActualId && u.Activo && u.Rol != null &&
                           u.Rol.Nombre == NombresDeRol.Administrador, cancellationToken);
        if (!autorizado)
            throw new UnauthorizedAccessException("Los reportes están reservados al Administrador.");
    }

    private static void ValidarRango(DateOnly desde, DateOnly hasta)
    {
        if (hasta < desde)
            throw new ArgumentException("La fecha final no puede ser anterior a la fecha inicial.");
    }

    private static (DateTime DesdeUtc, DateTime HastaUtc) ObtenerRangoUtc(DateOnly desde, DateOnly hasta)
    {
        var zona = ObtenerZonaHorariaNegocio();
        var inicioLocal = DateTime.SpecifyKind(desde.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        var finLocal = DateTime.SpecifyKind(hasta.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        return (TimeZoneInfo.ConvertTimeToUtc(inicioLocal, zona), TimeZoneInfo.ConvertTimeToUtc(finLocal, zona));
    }

    private static DateOnly ObtenerFechaLocal(DateTime fechaUtc)
    {
        var fechaConKind = DateTime.SpecifyKind(fechaUtc, DateTimeKind.Utc);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(fechaConKind, ObtenerZonaHorariaNegocio()));
    }

    private static TimeZoneInfo ObtenerZonaHorariaNegocio()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Santo_Domingo"); }
        catch (TimeZoneNotFoundException)
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("SA Western Standard Time"); }
            catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
        }
        catch (InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    }
}
