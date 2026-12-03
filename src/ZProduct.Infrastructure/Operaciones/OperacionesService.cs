using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZProduct.Application.Operaciones;
using ZProduct.Domain.Auditoria;
using ZProduct.Domain.Comercial;
using ZProduct.Domain.CuentasPorCobrar;
using ZProduct.Domain.Inventario;
using ZProduct.Domain.Seguridad;
using ZProduct.Domain.Ventas;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Infrastructure.Operaciones;

/// <summary>
/// Operaciones transaccionales del MVP: venta al contado e inventario.
/// La lectura/bloqueo de productos se realiza dentro de la transacción para evitar
/// vender existencias que otra operación ya haya consumido.
/// </summary>
public sealed class OperacionesService(IDbContextFactory<PosDbContext> contextFactory) : IOperacionesService
{
    private static readonly HashSet<string> MetodosPago = new(StringComparer.Ordinal) { "EFECTIVO", "TARJETA", "TRANSFERENCIA", "OTRO" };

    public async Task<IReadOnlyList<ProductoParaVenta>> BuscarProductosParaVentaAsync(
        string? busqueda, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Productos.AsNoTracking().Where(p => p.Activo && p.Existencia > 0);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim();
            query = query.Where(p => EF.Functions.ILike(p.Nombre, $"%{termino}%") ||
                                     EF.Functions.ILike(p.Sku, $"%{termino}%"));
        }

        return await query.OrderBy(p => p.Nombre)
            .Take(100)
            .Select(p => new ProductoParaVenta(p.Id, p.Sku, p.Nombre, p.Precio, p.Existencia, p.StockMinimo))
            .ToListAsync(cancellationToken);
    }

    public Task<ResultadoVenta> RegistrarVentaContadoAsync(
        IReadOnlyList<LineaVentaSolicitud> lineas, string metodoPago,
        decimal? montoRecibido, string? referencia, long usuarioActualId,
        CancellationToken cancellationToken = default)
        => RegistrarVentaInternaAsync(lineas, "CONTADO", null, null, metodoPago,
            montoRecibido, referencia, usuarioActualId, cancellationToken);

    public Task<ResultadoVenta> RegistrarVentaCreditoAsync(
        IReadOnlyList<LineaVentaSolicitud> lineas, long clienteId, DateOnly? fechaVencimiento,
        long usuarioActualId, CancellationToken cancellationToken = default)
        => RegistrarVentaInternaAsync(lineas, "CREDITO", clienteId, fechaVencimiento,
            null, null, null, usuarioActualId, cancellationToken);

    private async Task<ResultadoVenta> RegistrarVentaInternaAsync(
        IReadOnlyList<LineaVentaSolicitud> lineas, string modalidad, long? clienteId,
        DateOnly? fechaVencimiento, string? metodoPago, decimal? montoRecibido,
        string? referencia, long usuarioActualId, CancellationToken cancellationToken)
    {
        modalidad = modalidad.Trim().ToUpperInvariant();
        metodoPago = (metodoPago ?? string.Empty).Trim().ToUpperInvariant();
        referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        var esCredito = modalidad == "CREDITO";
        if (usuarioActualId <= 0 || lineas is null || lineas.Count == 0 ||
            (esCredito && (!clienteId.HasValue || clienteId.Value <= 0)) ||
            (!esCredito && (modalidad != "CONTADO" || !MetodosPago.Contains(metodoPago))) ||
            referencia?.Length > 100)
            return new(false, "datos-invalidos");

        var cantidades = new Dictionary<long, decimal>();
        foreach (var linea in lineas)
        {
            if (linea.ProductoId <= 0 || !CantidadValida(linea.Cantidad))
                return new(false, "cantidad-invalida");
            cantidades[linea.ProductoId] = cantidades.GetValueOrDefault(linea.ProductoId) + linea.Cantidad;
            if (!CantidadValida(cantidades[linea.ProductoId])) return new(false, "cantidad-invalida");
        }

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaccion = await db.Database.BeginTransactionAsync(cancellationToken);

        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId, cancellationToken);
        if (usuario is null || !usuario.Activo ||
            usuario.Rol?.Nombre is not (NombresDeRol.Administrador or NombresDeRol.Cajero))
            return new(false, "usuario-no-autorizado");

        Cliente? cliente = null;
        if (esCredito)
        {
            var clientesBloqueados = await db.Clientes
                .FromSqlInterpolated($"SELECT * FROM pos.clientes WHERE id = {clienteId!.Value} FOR UPDATE")
                .ToListAsync(cancellationToken);
            cliente = clientesBloqueados.SingleOrDefault();
            if (cliente is null) return new(false, "cliente-no-encontrado");
            if (!cliente.Activo) return new(false, "cliente-inactivo");
        }

        var ids = cantidades.Keys.OrderBy(id => id).ToArray();
        var productos = await db.Productos
            .FromSqlInterpolated($"SELECT * FROM pos.productos WHERE id = ANY ({ids}) ORDER BY id FOR UPDATE")
            .ToListAsync(cancellationToken);
        if (productos.Count != ids.Length) return new(false, "producto-no-encontrado");

        var porId = productos.ToDictionary(p => p.Id);
        foreach (var (productoId, cantidad) in cantidades)
        {
            var producto = porId[productoId];
            if (!producto.Activo) return new(false, "producto-inactivo");
            if (producto.ImpuestoId.HasValue) return new(false, "impuesto-pendiente-de-definir");
            if (producto.Precio <= 0) return new(false, "precio-no-valido");
            if (cantidad > producto.Existencia) return new(false, "stock-insuficiente");
        }

        var lineasCalculadas = cantidades.OrderBy(x => porId[x.Key].Nombre)
            .Select(x => new
            {
                Producto = porId[x.Key],
                Cantidad = x.Value,
                Importe = decimal.Round(porId[x.Key].Precio * x.Value, 2, MidpointRounding.AwayFromZero)
            }).ToList();
        var subtotal = lineasCalculadas.Sum(x => x.Importe);
        if (!DineroValido(subtotal) || subtotal <= 0) return new(false, "total-no-valido");

        decimal? cambio = null;
        if (!esCredito && metodoPago == "EFECTIVO")
        {
            if (!montoRecibido.HasValue || !DineroValido(montoRecibido.Value) || montoRecibido.Value < subtotal)
                return new(false, "efectivo-insuficiente");
            cambio = decimal.Round(montoRecibido.Value - subtotal, 2, MidpointRounding.AwayFromZero);
        }

        if (esCredito && cliente!.LimiteCredito.HasValue)
        {
            var deudaActual = await db.CuentasPorCobrar
                .Where(c => c.ClienteId == cliente.Id && c.Estado == "PENDIENTE")
                .Select(c => (decimal?)c.SaldoPendiente).SumAsync(cancellationToken) ?? 0m;
            if (deudaActual + subtotal > cliente.LimiteCredito.Value)
                return new(false, "limite-credito-excedido");
        }

        var secuencia = await db.Database
            .SqlQueryRaw<long>("SELECT nextval('pos.seq_venta_numero') AS \"Value\"")
            .SingleAsync(cancellationToken);
        var numero = $"V-{secuencia:D6}";
        const decimal descuento = 0m;
        const decimal impuesto = 0m;
        var venta = new Venta(numero, usuarioActualId, subtotal, descuento, impuesto,
            subtotal, modalidad, clienteId);
        db.Ventas.Add(venta);
        foreach (var linea in lineasCalculadas)
        {
            venta.Detalles.Add(new DetalleVenta(linea.Producto.Id, linea.Cantidad,
                linea.Producto.Precio, descuentoLinea: 0m, impuestoMonto: 0m, importeLinea: linea.Importe));
        }
        if (!esCredito)
        {
            venta.Pagos.Add(new PagoVenta(metodoPago, subtotal,
                metodoPago == "EFECTIVO" ? montoRecibido : null,
                cambio, referencia, usuarioActualId));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            foreach (var linea in lineasCalculadas)
            {
                linea.Producto.RegistrarSalida(linea.Cantidad);
                db.MovimientosInventario.Add(new MovimientoInventario(linea.Producto.Id, "SALIDA",
                    linea.Cantidad, $"Venta {numero}", "VENTA", venta.Id, usuarioActualId));
            }
            if (esCredito)
                db.CuentasPorCobrar.Add(new CuentaPorCobrar(cliente!.Id, venta.Id, subtotal, fechaVencimiento));

            var datosAuditoria = JsonSerializer.Serialize(new
            {
                venta.Numero, venta.Total, venta.Modalidad, venta.ClienteId,
                lineas = lineasCalculadas.Select(x => new { x.Producto.Id, x.Producto.Sku, x.Cantidad, x.Producto.Precio })
            });
            db.Auditoria.Add(new RegistroAuditoria(usuarioActualId, "VENTA_REGISTRADA", "VENTA", venta.Id, datosAuditoria));
            await db.SaveChangesAsync(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);

            var comprobante = new ComprobanteVenta(venta.Id, venta.Numero, venta.FechaHora, usuario.Nombre,
                venta.Subtotal, venta.DescuentoTotal, venta.ImpuestoTotal, venta.Total,
                esCredito ? "CRÉDITO" : metodoPago,
                !esCredito && metodoPago == "EFECTIVO" ? montoRecibido : null,
                cambio,
                lineasCalculadas.Select(x => new LineaComprobante(x.Producto.Id, x.Producto.Sku,
                    x.Producto.Nombre, x.Cantidad, x.Producto.Precio, x.Importe)).ToList(),
                venta.Modalidad, cliente?.Nombre);
            return new(true, esCredito ? "venta-credito-registrada" : "venta-registrada", comprobante);
        }
        catch (ArgumentException)
        {
            await transaccion.RollbackAsync(cancellationToken);
            return new(false, "datos-invalidos");
        }
        catch (InvalidOperationException)
        {
            await transaccion.RollbackAsync(cancellationToken);
            return new(false, "stock-insuficiente");
        }
    }

    public async Task<IReadOnlyList<VentaResumen>> ListarVentasAsync(
        long usuarioActualId, string? busqueda, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario is null) return [];
        var esAdministrador = usuario.Rol?.Nombre == NombresDeRol.Administrador;

        var query = from venta in db.Ventas.AsNoTracking()
                    join cajero in db.Usuarios.AsNoTracking() on venta.CajeroId equals cajero.Id
                    where esAdministrador || venta.CajeroId == usuarioActualId
                    select new
                    {
                        venta.Id, venta.Numero, venta.FechaHora, Cajero = cajero.Nombre,
                        venta.Modalidad, venta.Estado, venta.Total,
                        MetodoPago = venta.Modalidad == "CREDITO" ? "CRÉDITO" :
                            db.PagosVenta.Where(p => p.VentaId == venta.Id)
                                .Select(p => p.MetodoPago).FirstOrDefault() ?? "—",
                        Cliente = db.Clientes.Where(c => c.Id == venta.ClienteId).Select(c => c.Nombre).FirstOrDefault()
                    };

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim();
            query = query.Where(v => EF.Functions.ILike(v.Numero, $"%{termino}%") ||
                                     EF.Functions.ILike(v.Cajero, $"%{termino}%") ||
                                     (v.Cliente != null && EF.Functions.ILike(v.Cliente, $"%{termino}%")));
        }

        return await query.OrderByDescending(v => v.FechaHora).Take(100)
            .Select(v => new VentaResumen(v.Id, v.Numero, v.FechaHora, v.Cajero,
                v.Modalidad, v.Estado, v.Total, v.MetodoPago, v.Cliente))
            .ToListAsync(cancellationToken);
    }

    public async Task<ComprobanteVenta?> ObtenerComprobanteAsync(
        long ventaId, long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario is null) return null;

        var venta = await db.Ventas.AsNoTracking()
            .Include(v => v.Detalles).ThenInclude(d => d.Producto)
            .Include(v => v.Pagos)
            .SingleOrDefaultAsync(v => v.Id == ventaId, cancellationToken);
        if (venta is null) return null;
        if (usuario.Rol?.Nombre != NombresDeRol.Administrador && venta.CajeroId != usuarioActualId)
            return null;

        var cajero = await db.Usuarios.AsNoTracking()
            .Where(u => u.Id == venta.CajeroId)
            .Select(u => u.Nombre)
            .SingleAsync(cancellationToken);
        var pago = venta.Pagos.OrderBy(p => p.Id).FirstOrDefault();
        var clienteNombre = venta.ClienteId.HasValue
            ? await db.Clientes.AsNoTracking().Where(c => c.Id == venta.ClienteId.Value)
                .Select(c => c.Nombre).SingleOrDefaultAsync(cancellationToken)
            : null;
        return new ComprobanteVenta(venta.Id, venta.Numero, venta.FechaHora, cajero,
            venta.Subtotal, venta.DescuentoTotal, venta.ImpuestoTotal, venta.Total,
            venta.Modalidad == "CREDITO" ? "CRÉDITO" : pago?.MetodoPago ?? "—",
            pago?.MontoRecibido, pago?.Cambio,
            venta.Detalles.OrderBy(d => d.Id).Select(d => new LineaComprobante(
                d.ProductoId, d.Producto?.Sku ?? "", d.Producto?.Nombre ?? "Producto no disponible",
                d.Cantidad, d.PrecioUnitario, d.ImporteLinea)).ToList(),
            venta.Modalidad, clienteNombre);
    }

    public async Task<IReadOnlyList<ProductoInventario>> ListarInventarioAsync(
        string? busqueda, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Productos.AsNoTracking().Include(p => p.Categoria).Where(p => p.Activo);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim();
            query = query.Where(p => EF.Functions.ILike(p.Nombre, $"%{termino}%") ||
                                     EF.Functions.ILike(p.Sku, $"%{termino}%"));
        }

        return await query.OrderBy(p => p.Nombre)
            .Select(p => new ProductoInventario(p.Id, p.Sku, p.Nombre, p.Categoria!.Nombre,
                p.Existencia, p.StockMinimo, p.Existencia <= p.StockMinimo))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MovimientoListado>> ListarMovimientosAsync(
        long? productoId = null, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = from movimiento in db.MovimientosInventario.AsNoTracking()
                    join producto in db.Productos.AsNoTracking() on movimiento.ProductoId equals producto.Id
                    join usuario in db.Usuarios.AsNoTracking() on movimiento.UsuarioId equals usuario.Id
                    select new
                    {
                        movimiento.Id, Producto = producto.Nombre, producto.Sku,
                        movimiento.Tipo, movimiento.Cantidad, movimiento.Motivo,
                        Usuario = usuario.Nombre, movimiento.Fecha, movimiento.ReferenciaTipo,
                        movimiento.ProductoId
                    };
        if (productoId.HasValue) query = query.Where(m => m.ProductoId == productoId.Value);
        return await query.OrderByDescending(m => m.Fecha).Take(150)
            .Select(m => new MovimientoListado(m.Id, m.Producto, m.Sku, m.Tipo, m.Cantidad,
                m.Motivo, m.Usuario, m.Fecha, m.ReferenciaTipo))
            .ToListAsync(cancellationToken);
    }

    public async Task<ResultadoMovimiento> RegistrarMovimientoManualAsync(
        long productoId, string tipo, decimal cantidad, string motivo, bool esAjuste,
        long usuarioActualId, CancellationToken cancellationToken = default)
    {
        tipo = (tipo ?? string.Empty).Trim().ToUpperInvariant();
        motivo = (motivo ?? string.Empty).Trim();
        if (productoId <= 0 || usuarioActualId <= 0 || tipo is not ("ENTRADA" or "SALIDA") ||
            !CantidadValida(cantidad) || string.IsNullOrWhiteSpace(motivo) || motivo.Length > 220)
            return new(false, "datos-invalidos");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaccion = await db.Database.BeginTransactionAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre != NombresDeRol.Administrador)
        {
            await transaccion.RollbackAsync(cancellationToken);
            return new(false, "solo-administrador");
        }

        var productosBloqueados = await db.Productos
            .FromSqlInterpolated($"SELECT * FROM pos.productos WHERE id = {productoId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var producto = productosBloqueados.SingleOrDefault();
        if (producto is null)
        {
            await transaccion.RollbackAsync(cancellationToken);
            return new(false, "producto-no-encontrado");
        }
        if (!producto.Activo)
        {
            await transaccion.RollbackAsync(cancellationToken);
            return new(false, "producto-inactivo");
        }

        var existenciaAnterior = producto.Existencia;
        try
        {
            if (tipo == "ENTRADA") producto.RegistrarEntrada(cantidad);
            else producto.RegistrarSalida(cantidad);
        }
        catch (InvalidOperationException)
        {
            await transaccion.RollbackAsync(cancellationToken);
            return new(false, "stock-insuficiente");
        }
        catch (ArgumentOutOfRangeException)
        {
            await transaccion.RollbackAsync(cancellationToken);
            return new(false, "cantidad-invalida");
        }

        var referenciaTipo = esAjuste ? "AJUSTE" : "MANUAL";
        var sentido = tipo == "ENTRADA" ? "aumento" : "disminución";
        var motivoRegistrado = esAjuste ? $"Ajuste ({sentido}): {motivo}" : motivo;
        var movimiento = new MovimientoInventario(producto.Id, tipo, cantidad,
            motivoRegistrado, referenciaTipo, null, usuarioActualId);
        db.MovimientosInventario.Add(movimiento);
        var datosAuditoria = JsonSerializer.Serialize(new
        {
            producto.Id, producto.Sku, tipo, cantidad, existenciaAnterior,
            existenciaNueva = producto.Existencia, motivo = motivoRegistrado
        });
        db.Auditoria.Add(new RegistroAuditoria(usuarioActualId, "INVENTARIO_MODIFICADO",
            "PRODUCTO", producto.Id, datosAuditoria));

        await db.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return new(true, "movimiento-registrado");
    }

    private static bool CantidadValida(decimal cantidad)
        => cantidad > 0 && cantidad <= 999999999.999m && decimal.Round(cantidad, 3) == cantidad;

    private static bool DineroValido(decimal importe)
        => importe >= 0 && importe <= 9999999999.99m && decimal.Round(importe, 2) == importe;
}
