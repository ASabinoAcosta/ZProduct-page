using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZProduct.Application.Comercial;
using ZProduct.Domain.Auditoria;
using ZProduct.Domain.Comercial;
using ZProduct.Domain.Seguridad;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Infrastructure.Comercial;

public sealed class ProveedoresService(IDbContextFactory<PosDbContext> contextFactory) : IProveedoresService
{
    public async Task<IReadOnlyList<ProveedorListado>> ListarProveedoresAsync(
        string? busqueda, bool incluirInactivos, long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre != NombresDeRol.Administrador) return [];
        var query = db.Proveedores.AsNoTracking().AsQueryable();
        if (!incluirInactivos) query = query.Where(p => p.Activo);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var term = busqueda.Trim();
            query = query.Where(p => EF.Functions.ILike(p.Nombre, $"%{term}%") ||
                (p.Contacto != null && EF.Functions.ILike(p.Contacto, $"%{term}%")) ||
                (p.Telefono != null && EF.Functions.ILike(p.Telefono, $"%{term}%")));
        }
        return await query.OrderBy(p => p.Nombre)
            .Select(p => new ProveedorListado(p.Id, p.Nombre, p.Contacto, p.Telefono, p.Email, p.Activo))
            .Take(500).ToListAsync(cancellationToken);
    }

    public async Task<ResultadoProveedor> GuardarProveedorAsync(
        long? id, string nombre, string? contacto, string? telefono, string? email,
        long usuarioActualId, CancellationToken cancellationToken = default)
    {
        nombre = nombre?.Trim() ?? string.Empty;
        contacto = Normalizar(contacto); telefono = Normalizar(telefono); email = Normalizar(email);
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 150 || contacto?.Length > 150 ||
            telefono?.Length > 30 || email?.Length > 150 || (email is not null && !email.Contains('@')))
            return new(false, "datos-invalidos");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre != NombresDeRol.Administrador) return new(false, "solo-administrador");

        Proveedor? proveedor;
        var esNuevo = !id.HasValue;
        string? datosAntes = null;
        if (id.HasValue)
        {
            proveedor = await db.Proveedores.SingleOrDefaultAsync(p => p.Id == id.Value, cancellationToken);
            if (proveedor is null) return new(false, "no-encontrado");
            datosAntes = JsonSerializer.Serialize(new
            {
                proveedor.Nombre, proveedor.Contacto, proveedor.Telefono, proveedor.Email, proveedor.Activo
            });
            proveedor.Actualizar(nombre, contacto, telefono, email);
        }
        else
        {
            proveedor = new Proveedor(nombre, contacto, telefono, email);
            db.Proveedores.Add(proveedor);
        }

        await db.SaveChangesAsync(cancellationToken);
        db.Auditoria.Add(new RegistroAuditoria(usuarioActualId,
            esNuevo ? "PROVEEDOR_CREADO" : "PROVEEDOR_ACTUALIZADO", "PROVEEDOR", proveedor.Id,
            JsonSerializer.Serialize(new { proveedor.Nombre, proveedor.Contacto, proveedor.Telefono, proveedor.Email, proveedor.Activo }),
            datosAntes));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new(true, esNuevo ? "creado" : "actualizado");
    }

    public async Task<ResultadoProveedor> CambiarEstadoProveedorAsync(
        long id, bool activo, long usuarioActualId, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var usuario = await db.Usuarios.Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioActualId && u.Activo, cancellationToken);
        if (usuario?.Rol?.Nombre != NombresDeRol.Administrador) return new(false, "solo-administrador");
        var proveedor = await db.Proveedores.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (proveedor is null) return new(false, "no-encontrado");
        var datosAntes = JsonSerializer.Serialize(new
        {
            proveedor.Nombre, proveedor.Contacto, proveedor.Telefono, proveedor.Email, proveedor.Activo
        });
        proveedor.CambiarEstado(activo);
        var datosDespues = JsonSerializer.Serialize(new
        {
            proveedor.Nombre, proveedor.Contacto, proveedor.Telefono, proveedor.Email, proveedor.Activo
        });
        db.Auditoria.Add(new RegistroAuditoria(usuarioActualId,
            activo ? "PROVEEDOR_ACTIVADO" : "PROVEEDOR_DESACTIVADO",
            "PROVEEDOR", proveedor.Id, datosDespues, datosAntes));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new(true, activo ? "activado" : "desactivado");
    }

    private static string? Normalizar(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
