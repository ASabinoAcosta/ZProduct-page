using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZProduct.Application.Usuarios;
using ZProduct.Domain.Seguridad;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Infrastructure.Usuarios;

public sealed class AdministracionUsuariosService(
    IDbContextFactory<PosDbContext> contextFactory,
    IPasswordHasher<Usuario> passwordHasher) : IAdministracionUsuariosService
{
    public async Task<IReadOnlyList<UsuarioListado>> ListarUsuariosAsync(
        string? busqueda, bool incluirInactivos, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Usuarios.AsNoTracking().Include(u => u.Rol).AsQueryable();
        if (!incluirInactivos) query = query.Where(u => u.Activo);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim();
            query = query.Where(u => EF.Functions.ILike(u.Nombre, $"%{termino}%") ||
                                     EF.Functions.ILike(u.Username, $"%{termino}%") ||
                                     (u.Email != null && EF.Functions.ILike(u.Email, $"%{termino}%")));
        }

        return await query.OrderBy(u => u.Nombre)
            .Select(u => new UsuarioListado(u.Id, u.Nombre, u.Username, u.Email,
                u.RolId, u.Rol!.Nombre, u.Activo, u.UltimoAcceso))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RolDisponible>> ObtenerRolesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Roles.AsNoTracking()
            .OrderBy(r => r.Id)
            .Select(r => new RolDisponible(r.Id, r.Nombre))
            .ToListAsync(cancellationToken);
    }

    public async Task<ResultadoUsuario> GuardarUsuarioAsync(
        long? id, string nombre, string username, string? email, short rolId,
        string? password, long usuarioActualId, CancellationToken cancellationToken = default)
    {
        nombre = nombre?.Trim() ?? string.Empty;
        username = username?.Trim() ?? string.Empty;
        email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        password ??= string.Empty;

        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 150 ||
            string.IsNullOrWhiteSpace(username) || username.Length > 50 ||
            (email is not null && (email.Length > 150 || !email.Contains('@'))) ||
            rolId <= 0 || (password.Length > 0 && (password.Length < 8 || password.Length > 200)) ||
            (!id.HasValue && string.IsNullOrEmpty(password)))
            return new(false, "datos-invalidos");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "LOCK TABLE pos.usuarios IN SHARE ROW EXCLUSIVE MODE;", cancellationToken);

        var rol = await db.Roles.SingleOrDefaultAsync(r => r.Id == rolId, cancellationToken);
        if (rol is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(false, "rol-no-encontrado");
        }

        Usuario usuario;
        if (id.HasValue)
        {
            var usuarioExistente = await db.Usuarios.SingleOrDefaultAsync(
                u => u.Id == id.Value, cancellationToken);
            if (usuarioExistente is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new(false, "no-encontrado");
            }

            usuario = usuarioExistente;

            if (usuario.Id == usuarioActualId && usuario.RolId != rolId)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new(false, "no-puede-cambiar-su-propio-rol");
            }

            var rolAdministrador = await db.Roles
                .SingleOrDefaultAsync(r => r.Nombre == NombresDeRol.Administrador, cancellationToken);
            if (usuario.Activo && rolAdministrador is not null && usuario.RolId == rolAdministrador.Id &&
                rolId != rolAdministrador.Id)
            {
                var otrosAdministradores = await db.Usuarios.CountAsync(
                    u => u.Activo && u.RolId == rolAdministrador.Id && u.Id != usuario.Id, cancellationToken);
                if (otrosAdministradores == 0)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new(false, "ultimo-administrador");
                }
            }

            usuario.ActualizarDatos(nombre, username, email, rolId);
            if (!string.IsNullOrEmpty(password))
                usuario.CambiarPasswordHash(passwordHasher.HashPassword(usuario, password));
        }
        else
        {
            usuario = new Usuario(nombre, username, "HASH-PENDIENTE", rolId, email);
            usuario.CambiarPasswordHash(passwordHasher.HashPassword(usuario, password));
            db.Usuarios.Add(usuario);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(true, id.HasValue ? "actualizado" : "creado");
        }
        catch (DbUpdateException ex) when (EsViolacionUnica(ex))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(false, "usuario-o-correo-duplicado");
        }
        catch (ArgumentException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(false, "datos-invalidos");
        }
    }

    public async Task<ResultadoUsuario> CambiarEstadoUsuarioAsync(
        long id, bool activo, long usuarioActualId, CancellationToken cancellationToken = default)
    {
        if (id == usuarioActualId && !activo)
            return new(false, "no-puede-desactivarse-a-si-mismo");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "LOCK TABLE pos.usuarios IN SHARE ROW EXCLUSIVE MODE;", cancellationToken);

        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (usuario is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(false, "no-encontrado");
        }

        if (!activo && usuario.Activo)
        {
            var rolAdministrador = await db.Roles
                .SingleOrDefaultAsync(r => r.Nombre == NombresDeRol.Administrador, cancellationToken);
            if (rolAdministrador is not null && usuario.RolId == rolAdministrador.Id)
            {
                var otrosAdministradores = await db.Usuarios.CountAsync(
                    u => u.Activo && u.RolId == rolAdministrador.Id && u.Id != usuario.Id, cancellationToken);
                if (otrosAdministradores == 0)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new(false, "ultimo-administrador");
                }
            }
        }

        usuario.CambiarEstado(activo);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(true, activo ? "activado" : "desactivado");
    }

    private static bool EsViolacionUnica(DbUpdateException exception)
        => exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
