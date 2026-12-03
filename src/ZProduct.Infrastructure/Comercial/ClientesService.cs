using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZProduct.Application.Comercial;
using ZProduct.Domain.Auditoria;
using ZProduct.Domain.Comercial;
using ZProduct.Domain.Seguridad;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Infrastructure.Comercial;

public sealed class ClientesService(IDbContextFactory<PosDbContext> contextFactory) : IClientesService
{
    public async Task<IReadOnlyList<ClienteListado>> ListarClientesAsync(
        string? busqueda, bool incluirInactivos, long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre != NombresDeRol.Administrador) return [];

        var query = db.Clientes.AsNoTracking().AsQueryable();
        if (!incluirInactivos) query = query.Where(c => c.Activo);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var term = busqueda.Trim();
            query = query.Where(c => EF.Functions.ILike(c.Nombre, $"%{term}%") ||
                (c.Telefono != null && EF.Functions.ILike(c.Telefono, $"%{term}%")) ||
                (c.Email != null && EF.Functions.ILike(c.Email, $"%{term}%")));
        }

        return await query.OrderBy(c => c.Nombre)
            .Select(c => new ClienteListado(c.Id, c.Nombre, c.Telefono, c.Email, c.Direccion,
                c.LimiteCredito,
                db.CuentasPorCobrar.Where(a => a.ClienteId == c.Id && a.Estado == "PENDIENTE")
                    .Select(a => (decimal?)a.SaldoPendiente).Sum() ?? 0m,
                c.Activo))
            .Take(500).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ClienteVentaOpcion>> ListarClientesParaVentaAsync(
        long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre is not (NombresDeRol.Administrador or NombresDeRol.Cajero)) return [];

        return await db.Clientes.AsNoTracking().Where(c => c.Activo).OrderBy(c => c.Nombre)
            .Select(c => new ClienteVentaOpcion(c.Id, c.Nombre, c.Telefono, c.LimiteCredito,
                db.CuentasPorCobrar.Where(a => a.ClienteId == c.Id && a.Estado == "PENDIENTE")
                    .Select(a => (decimal?)a.SaldoPendiente).Sum() ?? 0m))
            .Take(500).ToListAsync(cancellationToken);
    }

    public async Task<ResultadoCliente> GuardarClienteAsync(
        long? id, string nombre, string? telefono, string? email, string? direccion,
        decimal? limiteCredito, long usuarioActualId, CancellationToken cancellationToken = default)
    {
        nombre = nombre?.Trim() ?? string.Empty;
        telefono = Normalizar(telefono);
        email = Normalizar(email);
        direccion = Normalizar(direccion);
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 150 || telefono?.Length > 30 ||
            email?.Length > 150 || (email is not null && !email.Contains('@')) || direccion?.Length > 255 ||
            (limiteCredito.HasValue && (limiteCredito.Value < 0 || limiteCredito.Value > 9999999999.99m ||
                decimal.Round(limiteCredito.Value, 2) != limiteCredito.Value)))
            return new(false, "datos-invalidos");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre != NombresDeRol.Administrador)
            return new(false, "solo-administrador");

        Cliente? cliente;
        var esNuevo = !id.HasValue;
        string? datosAntes = null;
        if (id.HasValue)
        {
            cliente = await db.Clientes.SingleOrDefaultAsync(c => c.Id == id.Value, cancellationToken);
            if (cliente is null) return new(false, "no-encontrado");
            datosAntes = JsonSerializer.Serialize(new
            {
                cliente.Nombre, cliente.Telefono, cliente.Email, cliente.Direccion, cliente.LimiteCredito, cliente.Activo
            });
            cliente.Actualizar(nombre, telefono, email, direccion, limiteCredito);
        }
        else
        {
            cliente = new Cliente(nombre, telefono, email, direccion, limiteCredito);
            db.Clientes.Add(cliente);
        }

        await db.SaveChangesAsync(cancellationToken);
        db.Auditoria.Add(new RegistroAuditoria(usuarioActualId,
            esNuevo ? "CLIENTE_CREADO" : "CLIENTE_ACTUALIZADO", "CLIENTE", cliente.Id,
            JsonSerializer.Serialize(new { cliente.Nombre, cliente.Telefono, cliente.Email, cliente.LimiteCredito, cliente.Activo }),
            datosAntes));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new(true, esNuevo ? "creado" : "actualizado");
    }

    public async Task<ResultadoCliente> CambiarEstadoClienteAsync(
        long id, bool activo, long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre != NombresDeRol.Administrador) return new(false, "solo-administrador");
        var cliente = await db.Clientes.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (cliente is null) return new(false, "no-encontrado");
        var datosAntes = JsonSerializer.Serialize(new
        {
            cliente.Nombre, cliente.LimiteCredito, cliente.Activo
        });
        cliente.CambiarEstado(activo);
        var datosDespues = JsonSerializer.Serialize(new
        {
            cliente.Nombre, cliente.LimiteCredito, cliente.Activo
        });
        db.Auditoria.Add(new RegistroAuditoria(usuarioActualId,
            activo ? "CLIENTE_ACTIVADO" : "CLIENTE_DESACTIVADO",
            "CLIENTE", cliente.Id, datosDespues, datosAntes));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new(true, activo ? "activado" : "desactivado");
    }

    private static string? Normalizar(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
