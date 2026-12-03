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
/// Operaciones transaccionales del MVP: ventas al contado/crédito, anulación total e inventario.
/// La lectura/bloqueo de productos se realiza dentro de la transacción para evitar
/// vender existencias que otra operación ya haya consumido o reintegrarlas dos veces.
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
                metodoPago = esCredito ? "CREDITO" : metodoPago,
                montoRecibido = esCredito ? null : montoRecibido,
                cambio,
                lineas = lineasCalculadas.Select(x => new
                {
                    productoId = x.Producto.Id, x.Producto.Sku, x.Producto.Nombre,
                    x.Cantidad, precioUnitario = x.Producto.Precio, x.Importe
                })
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

    public async Task<ResultadoAnulacionVenta> AnularVentaAsync(
        long ventaId, string motivo, long usuarioActualId, bool confirmacionFisicaYFinanciera,
        CancellationToken cancellationToken = default)
    {
        motivo = (motivo ?? string.Empty).Trim();
        if (ventaId <= 0 || usuarioActualId <= 0 || !confirmacionFisicaYFinanciera ||
            string.IsNullOrWhiteSpace(motivo) || motivo.Length > 255)
            return new(false, "datos-invalidos");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaccion = await db.Database.BeginTransactionAsync(cancellationToken);

        async Task<ResultadoAnulacionVenta> RechazarAsync(string codigo)
        {
            await transaccion.RollbackAsync(cancellationToken);
            return new(false, codigo);
        }

        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre != NombresDeRol.Administrador)
            return await RechazarAsync("solo-administrador");

        // Bloquear primero la venta. Una segunda solicitud de anulación esperará y,
        // al continuar, encontrará Estado=ANULADA: nunca podrá duplicar reembolsos.
        var ventasBloqueadas = await db.Ventas
            .FromSqlInterpolated($"SELECT * FROM pos.ventas WHERE id = {ventaId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var venta = ventasBloqueadas.SingleOrDefault();
        if (venta is null) return await RechazarAsync("venta-no-encontrada");
        if (venta.Estado != "COMPLETADA") return await RechazarAsync("venta-ya-anulada");
        if (await db.Reembolsos.AnyAsync(r => r.VentaId == ventaId, cancellationToken))
            return await RechazarAsync("reembolso-existente");

        var detalles = await db.DetallesVenta
            .Where(d => d.VentaId == ventaId)
            .OrderBy(d => d.Id)
            .ToListAsync(cancellationToken);
        if (detalles.Count == 0 || detalles.Any(d => d.Cantidad <= 0m))
            return await RechazarAsync("detalle-venta-inconsistente");

        CuentaPorCobrar? cuenta = null;
        List<Abono> abonosActivos = [];
        List<PagoVenta> pagosVenta = [];
        decimal importeReembolsado;
        decimal saldoCreditoAnulado = 0m;

        if (venta.Modalidad == "CONTADO")
        {
            if (await db.CuentasPorCobrar.AnyAsync(c => c.VentaId == ventaId, cancellationToken))
                return await RechazarAsync("cuenta-credito-inconsistente");

            pagosVenta = await db.PagosVenta
                .Where(p => p.VentaId == ventaId)
                .OrderBy(p => p.Id)
                .ToListAsync(cancellationToken);
            if (pagosVenta.Count == 0 || pagosVenta.Any(p => p.Monto <= 0m) ||
                pagosVenta.Sum(p => p.Monto) != venta.Total)
                return await RechazarAsync("pago-inconsistente");

            importeReembolsado = pagosVenta.Sum(p => p.Monto);
        }
        else if (venta.Modalidad == "CREDITO")
        {
            if (venta.ClienteId is null)
                return await RechazarAsync("cuenta-credito-inconsistente");

            var cuentasBloqueadas = await db.CuentasPorCobrar
                .FromSqlInterpolated($"SELECT * FROM pos.cuentas_por_cobrar WHERE venta_id = {ventaId} FOR UPDATE")
                .ToListAsync(cancellationToken);
            cuenta = cuentasBloqueadas.SingleOrDefault();
            if (cuenta is null) return await RechazarAsync("cuenta-credito-no-encontrada");
            if (cuenta.Estado == "ANULADA" || cuenta.ClienteId != venta.ClienteId.Value ||
                cuenta.MontoOriginal != venta.Total)
                return await RechazarAsync("cuenta-credito-inconsistente");

            pagosVenta = await db.PagosVenta.Where(p => p.VentaId == ventaId).ToListAsync(cancellationToken);
            if (pagosVenta.Count > 0)
                return await RechazarAsync("pago-inconsistente");

            abonosActivos = await db.Abonos
                .Where(a => a.CuentaPorCobrarId == cuenta.Id && a.Estado == "ACTIVO")
                .OrderBy(a => a.Id)
                .ToListAsync(cancellationToken);
            var totalAbonado = abonosActivos.Sum(a => a.Monto);
            var saldoEsperado = decimal.Round(cuenta.MontoOriginal - totalAbonado, 2, MidpointRounding.AwayFromZero);
            if (abonosActivos.Any(a => a.Monto <= 0m) || totalAbonado > venta.Total ||
                saldoEsperado != cuenta.SaldoPendiente ||
                (cuenta.Estado == "PAGADA" && saldoEsperado != 0m) ||
                (cuenta.Estado == "PENDIENTE" && saldoEsperado <= 0m))
                return await RechazarAsync("cuenta-credito-inconsistente");

            importeReembolsado = totalAbonado;
            saldoCreditoAnulado = cuenta.SaldoPendiente;
        }
        else
        {
            return await RechazarAsync("modalidad-venta-invalida");
        }

        // Los productos se bloquean en orden de ID, igual que en el registro de ventas,
        // evitando deadlocks y devolviendo exactamente las cantidades de la operación original.
        var cantidadesPorProducto = detalles
            .GroupBy(d => d.ProductoId)
            .ToDictionary(g => g.Key, g => g.Sum(d => d.Cantidad));
        var idsProductos = cantidadesPorProducto.Keys.OrderBy(id => id).ToArray();
        var productosBloqueados = await db.Productos
            .FromSqlInterpolated($"SELECT * FROM pos.productos WHERE id = ANY ({idsProductos}) ORDER BY id FOR UPDATE")
            .ToListAsync(cancellationToken);
        if (productosBloqueados.Count != idsProductos.Length)
            return await RechazarAsync("producto-no-encontrado");

        var productosPorId = productosBloqueados.ToDictionary(p => p.Id);
        var stockAntes = productosBloqueados.ToDictionary(p => p.Id, p => p.Existencia);
        var saldoPendienteAntes = cuenta?.SaldoPendiente;
        var estadoCuentaAntes = cuenta?.Estado;
        try
        {
            venta.Anular(motivo, usuarioActualId);

            foreach (var (productoId, cantidad) in cantidadesPorProducto)
            {
                var producto = productosPorId[productoId];
                producto.RegistrarEntrada(cantidad);
                var motivoMovimiento = $"Anulación venta {venta.Numero}: {motivo}";
                if (motivoMovimiento.Length > 255) motivoMovimiento = motivoMovimiento[..255];
                db.MovimientosInventario.Add(new MovimientoInventario(
                    productoId, "ENTRADA", cantidad, motivoMovimiento, "ANULACION", venta.Id, usuarioActualId));
            }

            var registrosReembolso = new List<object>();
            if (venta.Modalidad == "CONTADO")
            {
                foreach (var pago in pagosVenta)
                {
                    db.Reembolsos.Add(new Reembolso(venta.Id, pago.Id, null,
                        pago.Monto, pago.MetodoPago, motivo, usuarioActualId));
                    registrosReembolso.Add(new { origen = "PAGO_VENTA", id = pago.Id, pago.Monto, metodo = pago.MetodoPago });
                }
            }
            else
            {
                foreach (var abono in abonosActivos)
                {
                    abono.Anular();
                    db.Reembolsos.Add(new Reembolso(venta.Id, null, abono.Id,
                        abono.Monto, abono.MetodoPago, motivo, usuarioActualId));
                    registrosReembolso.Add(new { origen = "ABONO", id = abono.Id, abono.Monto, metodo = abono.MetodoPago });
                }
                cuenta!.Anular();
            }

            var antes = JsonSerializer.Serialize(new
            {
                venta.Numero,
                estado = "COMPLETADA",
                venta.Modalidad,
                venta.Total,
                saldoPendiente = saldoPendienteAntes,
                estadoCuenta = estadoCuentaAntes,
                productos = cantidadesPorProducto.Select(x => new
                {
                    productoId = x.Key, cantidad = x.Value, existencia = stockAntes[x.Key]
                })
            });
            var despues = JsonSerializer.Serialize(new
            {
                venta.Numero,
                estado = venta.Estado,
                venta.MotivoAnulacion,
                venta.AnuladaPor,
                venta.AnuladaAt,
                importeReembolsado,
                saldoCreditoAnulado,
                confirmacionFisicaYFinanciera,
                estadoCuenta = cuenta?.Estado,
                reembolsos = registrosReembolso,
                productos = cantidadesPorProducto.Select(x => new
                {
                    productoId = x.Key, cantidadReintegrada = x.Value,
                    existencia = productosPorId[x.Key].Existencia
                })
            });
            db.Auditoria.Add(new RegistroAuditoria(usuarioActualId, "VENTA_ANULADA", "VENTA",
                venta.Id, despues, antes));

            await db.SaveChangesAsync(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);
            return new(true, "anulacion-registrada", importeReembolsado, cantidadesPorProducto.Count, saldoCreditoAnulado);
        }
        catch (ArgumentOutOfRangeException)
        {
            return await RechazarAsync("existencia-maxima");
        }
        catch (ArgumentException)
        {
            return await RechazarAsync("datos-invalidos");
        }
        catch (InvalidOperationException)
        {
            return await RechazarAsync("venta-no-anulable");
        }
    }

    public async Task<IReadOnlyList<VentaResumen>> ListarVentasAsync(
        long usuarioActualId, FiltroHistorialVentas filtro, CancellationToken cancellationToken = default)
    {
        if (filtro is null) filtro = new FiltroHistorialVentas();
        if (filtro.Desde.HasValue && filtro.Hasta.HasValue && filtro.Hasta.Value < filtro.Desde.Value)
            return [];

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario is null || usuario.Rol?.Nombre is not (NombresDeRol.Administrador or NombresDeRol.Cajero))
            return [];
        var esAdministrador = usuario.Rol.Nombre == NombresDeRol.Administrador;

        // Los filtros se aplican a la entidad Venta antes de proyectar. De esta forma,
        // EF Core traduce las condiciones y subconsultas de filtro directamente a SQL.
        var ventas = db.Ventas.AsNoTracking()
            .Where(v => esAdministrador || v.CajeroId == usuarioActualId);

        if (filtro.Desde.HasValue)
        {
            var desdeUtc = ConvertirInicioDiaUtc(filtro.Desde.Value);
            ventas = ventas.Where(v => v.FechaHora >= desdeUtc);
        }
        if (filtro.Hasta.HasValue && filtro.Hasta.Value < DateOnly.MaxValue)
        {
            // El límite superior es exclusivo para incluir todas las horas del último día.
            var hastaExclusivoUtc = ConvertirInicioDiaUtc(filtro.Hasta.Value.AddDays(1));
            ventas = ventas.Where(v => v.FechaHora < hastaExclusivoUtc);
        }
        if (!string.IsNullOrWhiteSpace(filtro.Numero))
        {
            var numero = filtro.Numero.Trim();
            ventas = ventas.Where(v => EF.Functions.ILike(v.Numero, $"%{numero}%"));
        }
        if (!string.IsNullOrWhiteSpace(filtro.Cliente))
        {
            var cliente = filtro.Cliente.Trim();
            ventas = ventas.Where(v => v.ClienteId.HasValue && db.Clientes.Any(c =>
                c.Id == v.ClienteId.Value && EF.Functions.ILike(c.Nombre, $"%{cliente}%")));
        }
        if (!string.IsNullOrWhiteSpace(filtro.Cajero))
        {
            var cajero = filtro.Cajero.Trim();
            ventas = ventas.Where(v => db.Usuarios.Any(u =>
                u.Id == v.CajeroId && EF.Functions.ILike(u.Nombre, $"%{cajero}%")));
        }
        if (!string.IsNullOrWhiteSpace(filtro.Modalidad))
        {
            var modalidad = filtro.Modalidad.Trim().ToUpperInvariant();
            if (modalidad is "CONTADO" or "CREDITO")
                ventas = ventas.Where(v => v.Modalidad == modalidad);
        }
        if (!string.IsNullOrWhiteSpace(filtro.MetodoPago))
        {
            var metodo = filtro.MetodoPago.Trim().ToUpperInvariant();
            if (metodo == "CREDITO")
                ventas = ventas.Where(v => v.Modalidad == "CREDITO");
            else if (metodo is "EFECTIVO" or "TARJETA" or "TRANSFERENCIA" or "OTRO")
                ventas = ventas.Where(v => v.Modalidad == "CONTADO" &&
                    db.PagosVenta.Any(p => p.VentaId == v.Id && p.MetodoPago == metodo));
        }

        var filas = await (from venta in ventas
                           join cajero in db.Usuarios.AsNoTracking() on venta.CajeroId equals cajero.Id
                           orderby venta.FechaHora descending, venta.Id descending
                           select new
                           {
                               venta.Id,
                               venta.Numero,
                               venta.FechaHora,
                               Cajero = cajero.Nombre,
                               venta.Modalidad,
                               venta.Estado,
                               venta.Total,
                               MetodoPago = venta.Modalidad == "CREDITO" ? "CRÉDITO" :
                                   db.PagosVenta.Where(p => p.VentaId == venta.Id)
                                       .OrderBy(p => p.Id).Select(p => p.MetodoPago).FirstOrDefault() ?? "—",
                               Cliente = db.Clientes.Where(c => c.Id == venta.ClienteId)
                                   .Select(c => c.Nombre).FirstOrDefault()
                           })
            .Take(500)
            .ToListAsync(cancellationToken);

        return filas.Select(v => new VentaResumen(v.Id, v.Numero, v.FechaHora, v.Cajero,
            v.Modalidad, v.Estado, v.Total, v.MetodoPago, v.Cliente)).ToList();
    }

    private static DateTime ConvertirInicioDiaUtc(DateOnly fecha)
    {
        var zona = ObtenerZonaHorariaNegocio();
        var inicioLocal = DateTime.SpecifyKind(fecha.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(inicioLocal, zona);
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
        var montoReembolsado = await db.Reembolsos
            .Where(r => r.VentaId == venta.Id)
            .Select(r => (decimal?)r.Monto)
            .SumAsync(cancellationToken) ?? 0m;
        decimal saldoCreditoAnulado = 0m;
        if (venta.Estado == "ANULADA" && venta.Modalidad == "CREDITO")
        {
            var cuenta = await db.CuentasPorCobrar.AsNoTracking()
                .SingleOrDefaultAsync(c => c.VentaId == venta.Id, cancellationToken);
            var abonosReembolsados = await db.Reembolsos
                .Where(r => r.VentaId == venta.Id && r.AbonoId != null)
                .Select(r => (decimal?)r.Monto)
                .SumAsync(cancellationToken) ?? 0m;
            if (cuenta is not null)
                saldoCreditoAnulado = Math.Max(0m, cuenta.MontoOriginal - abonosReembolsados);
        }

        return new ComprobanteVenta(venta.Id, venta.Numero, venta.FechaHora, cajero,
            venta.Subtotal, venta.DescuentoTotal, venta.ImpuestoTotal, venta.Total,
            venta.Modalidad == "CREDITO" ? "CRÉDITO" : pago?.MetodoPago ?? "—",
            pago?.MontoRecibido, pago?.Cambio,
            venta.Detalles.OrderBy(d => d.Id).Select(d => new LineaComprobante(
                d.ProductoId, d.Producto?.Sku ?? "", d.Producto?.Nombre ?? "Producto no disponible",
                d.Cantidad, d.PrecioUnitario, d.ImporteLinea)).ToList(),
            venta.Modalidad, clienteNombre, venta.Estado, venta.MotivoAnulacion,
            montoReembolsado, saldoCreditoAnulado);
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
        var datosAntes = JsonSerializer.Serialize(new
        {
            producto.Id, producto.Sku, existencia = existenciaAnterior
        });
        var datosDespues = JsonSerializer.Serialize(new
        {
            producto.Id, producto.Sku, tipo, cantidad,
            existenciaAnterior, existenciaNueva = producto.Existencia,
            motivo = motivoRegistrado, referenciaTipo
        });
        db.Auditoria.Add(new RegistroAuditoria(usuarioActualId, "INVENTARIO_MODIFICADO",
            "PRODUCTO", producto.Id, datosDespues, datosAntes));

        await db.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return new(true, "movimiento-registrado");
    }

    private static bool CantidadValida(decimal cantidad)
        => cantidad > 0 && cantidad <= 999999999.999m && decimal.Round(cantidad, 3) == cantidad;

    private static bool DineroValido(decimal importe)
        => importe >= 0 && importe <= 9999999999.99m && decimal.Round(importe, 2) == importe;
}
