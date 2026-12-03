using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZProduct.Application.CuentasPorCobrar;
using ZProduct.Domain.Auditoria;
using ZProduct.Domain.CuentasPorCobrar;
using ZProduct.Domain.Seguridad;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Infrastructure.CuentasPorCobrar;

public sealed class CuentasPorCobrarService(IDbContextFactory<PosDbContext> contextFactory) : ICuentasPorCobrarService
{
    private static readonly HashSet<string> MetodosPago = new(StringComparer.Ordinal)
        { "EFECTIVO", "TARJETA", "TRANSFERENCIA", "OTRO" };

    public async Task<IReadOnlyList<CuentaPorCobrarListado>> ListarCuentasAsync(
        string? busqueda, string? estado, long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        var nombreRol = usuario?.Rol?.Nombre;
        if (nombreRol is not (NombresDeRol.Administrador or NombresDeRol.Cajero)) return [];
        var esAdmin = nombreRol == NombresDeRol.Administrador;

        var query = from cuenta in db.CuentasPorCobrar.AsNoTracking()
                    join venta in db.Ventas.AsNoTracking() on cuenta.VentaId equals venta.Id
                    join cliente in db.Clientes.AsNoTracking() on cuenta.ClienteId equals cliente.Id
                    join cajero in db.Usuarios.AsNoTracking() on venta.CajeroId equals cajero.Id
                    where esAdmin || venta.CajeroId == usuarioActualId
                    select new { cuenta, venta, cliente, cajero };

        if (!string.IsNullOrWhiteSpace(estado) && estado != "TODAS")
            query = query.Where(x => x.cuenta.Estado == estado);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var term = busqueda.Trim();
            query = query.Where(x => EF.Functions.ILike(x.venta.Numero, $"%{term}%") ||
                EF.Functions.ILike(x.cliente.Nombre, $"%{term}%") ||
                EF.Functions.ILike(x.cajero.Nombre, $"%{term}%"));
        }

        return await query.OrderByDescending(x => x.cuenta.FechaCreacion).Take(500)
            .Select(x => new CuentaPorCobrarListado(x.cuenta.Id, x.venta.Id, x.venta.Numero,
                x.cliente.Id, x.cliente.Nombre, x.cliente.Telefono, x.cajero.Nombre,
                x.cuenta.FechaCreacion, x.cuenta.FechaVencimiento, x.cuenta.MontoOriginal,
                x.cuenta.SaldoPendiente, x.cuenta.Estado))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AbonoListado>> ListarAbonosAsync(
        long cuentaId, long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        if (!await PuedeConsultarCuentaAsync(db, cuentaId, usuarioActualId, cancellationToken)) return [];

        return await (from abono in db.Abonos.AsNoTracking()
                      join usuario in db.Usuarios.AsNoTracking() on abono.UsuarioId equals usuario.Id
                      where abono.CuentaPorCobrarId == cuentaId
                      orderby abono.Fecha descending
                      select new AbonoListado(abono.Id, abono.Monto, abono.MetodoPago,
                          abono.Referencia, usuario.Nombre, abono.Fecha, abono.Estado))
            .Take(200).ToListAsync(cancellationToken);
    }

    public async Task<ResultadoAbono> RegistrarAbonoAsync(
        long cuentaId, decimal monto, string metodoPago, string? referencia,
        long usuarioActualId, CancellationToken cancellationToken = default)
    {
        metodoPago = (metodoPago ?? string.Empty).Trim().ToUpperInvariant();
        referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        if (cuentaId <= 0 || usuarioActualId <= 0 || monto <= 0 || monto > 9999999999.99m ||
            decimal.Round(monto, 2) != monto || !MetodosPago.Contains(metodoPago) || referencia?.Length > 100)
            return new(false, "datos-invalidos");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre is not (NombresDeRol.Administrador or NombresDeRol.Cajero))
            return new(false, "usuario-no-autorizado");

        // El bloqueo por fila impide que dos abonos concurrentes superen el saldo restante.
        var cuentasBloqueadas = await db.CuentasPorCobrar
            .FromSqlInterpolated($"SELECT * FROM pos.cuentas_por_cobrar WHERE id = {cuentaId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var cuenta = cuentasBloqueadas.SingleOrDefault();
        if (cuenta is null) return new(false, "cuenta-no-encontrada");

        var cajeroVenta = await db.Ventas.Where(v => v.Id == cuenta.VentaId)
            .Select(v => v.CajeroId).SingleOrDefaultAsync(cancellationToken);
        if (usuario.Rol.Nombre != NombresDeRol.Administrador && cajeroVenta != usuarioActualId)
            return new(false, "sin-permiso");
        if (cuenta.Estado != "PENDIENTE") return new(false, "cuenta-no-pendiente");
        if (monto > cuenta.SaldoPendiente) return new(false, "abono-supera-saldo");

        try
        {
            var datosAntes = JsonSerializer.Serialize(new
            {
                cuenta.VentaId, cuenta.ClienteId,
                saldoPendiente = cuenta.SaldoPendiente, cuenta.Estado
            });
            cuenta.AplicarAbono(monto);
            var abono = new Abono(cuenta.Id, monto, metodoPago, referencia, usuarioActualId);
            db.Abonos.Add(abono);
            var datosDespues = JsonSerializer.Serialize(new
            {
                cuenta.VentaId, cuenta.ClienteId, monto, metodoPago,
                saldoPendiente = cuenta.SaldoPendiente, cuenta.Estado, referencia
            });
            db.Auditoria.Add(new RegistroAuditoria(usuarioActualId, "ABONO_REGISTRADO", "CUENTA_POR_COBRAR",
                cuenta.Id, datosDespues, datosAntes));
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return new(true, "abono-registrado", cuenta.SaldoPendiente);
        }
        catch (ArgumentException)
        {
            await tx.RollbackAsync(cancellationToken);
            return new(false, "datos-invalidos");
        }
    }

    private static async Task<bool> PuedeConsultarCuentaAsync(
        PosDbContext db, long cuentaId, long usuarioActualId, CancellationToken cancellationToken)
    {
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre == NombresDeRol.Administrador) return true;
        if (usuario?.Rol?.Nombre != NombresDeRol.Cajero) return false;
        return await (from cuenta in db.CuentasPorCobrar.AsNoTracking()
                      join venta in db.Ventas.AsNoTracking() on cuenta.VentaId equals venta.Id
                      where cuenta.Id == cuentaId && venta.CajeroId == usuarioActualId
                      select cuenta.Id).AnyAsync(cancellationToken);
    }
}
