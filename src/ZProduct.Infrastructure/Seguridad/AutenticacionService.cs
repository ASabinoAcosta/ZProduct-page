using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZProduct.Application.Seguridad;
using ZProduct.Domain.Seguridad;
using ZProduct.Domain.Auditoria;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Infrastructure.Seguridad;

public sealed class AutenticacionService(
    IDbContextFactory<PosDbContext> contextFactory,
    IPasswordHasher<Usuario> passwordHasher) : IAutenticacionService
{
    public async Task<UsuarioAutenticado?> AutenticarAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            return null;

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var usuario = await db.Usuarios
            .Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Username == username.Trim(), cancellationToken);

        // No revelar si el usuario existe, está inactivo o la contraseña es incorrecta.
        if (usuario is null || !usuario.Activo || usuario.Rol is null)
            return null;

        var verificacion = passwordHasher.VerifyHashedPassword(usuario, usuario.PasswordHash, password);
        if (verificacion == PasswordVerificationResult.Failed)
            return null;

        if (verificacion == PasswordVerificationResult.SuccessRehashNeeded)
            usuario.CambiarPasswordHash(passwordHasher.HashPassword(usuario, password));

        usuario.RegistrarAcceso();
        db.Auditoria.Add(new RegistroAuditoria(usuario.Id, "INICIO_SESION", "USUARIO", usuario.Id,
            JsonSerializer.Serialize(new { usuario.Username, Rol = usuario.Rol.Nombre })));
        await db.SaveChangesAsync(cancellationToken);

        return new UsuarioAutenticado(usuario.Id, usuario.Nombre, usuario.Username, usuario.Rol.Nombre);
    }

    public async Task<bool> RequiereConfiguracionInicialAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return !await db.Usuarios.AnyAsync(cancellationToken);
    }

    public async Task RegistrarCierreSesionAsync(
        long usuarioId, CancellationToken cancellationToken = default)
    {
        if (usuarioId <= 0) return;

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var usuario = await db.Usuarios.AsNoTracking()
            .Where(u => u.Id == usuarioId)
            .Select(u => new { u.Id, u.Username, u.Nombre })
            .SingleOrDefaultAsync(cancellationToken);
        if (usuario is null) return;

        db.Auditoria.Add(new RegistroAuditoria(usuario.Id, "CIERRE_SESION", "USUARIO", usuario.Id,
            JsonSerializer.Serialize(new { usuario.Username, usuario.Nombre })));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ResultadoRegistroInicial> CrearAdministradorInicialAsync(
        string nombre,
        string username,
        string? email,
        string password,
        CancellationToken cancellationToken = default)
    {
        nombre = nombre?.Trim() ?? string.Empty;
        username = username?.Trim() ?? string.Empty;
        email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();

        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 150 ||
            string.IsNullOrWhiteSpace(username) || username.Length > 50 ||
            password.Length < 8 || password.Length > 200 ||
            (email is not null && (email.Length > 150 || !email.Contains('@'))))
        {
            return new ResultadoRegistroInicial(false, "datos-invalidos");
        }

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Evita que dos solicitudes simultáneas creen dos administradores iniciales.
        // El bloqueo dura únicamente hasta confirmar o revertir esta transacción.
        await db.Database.ExecuteSqlRawAsync(
            "LOCK TABLE pos.usuarios IN EXCLUSIVE MODE;",
            cancellationToken);

        if (await db.Usuarios.AnyAsync(cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ResultadoRegistroInicial(false, "ya-existen-usuarios");
        }

        var rolAdministrador = await db.Roles
            .SingleOrDefaultAsync(r => r.Nombre == NombresDeRol.Administrador, cancellationToken);

        if (rolAdministrador is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ResultadoRegistroInicial(false, "rol-no-encontrado");
        }

        // La entidad exige un hash al construirse. Se sustituye antes de persistir.
        var usuario = new Usuario(nombre, username, "HASH-PENDIENTE", rolAdministrador.Id, email);
        usuario.CambiarPasswordHash(passwordHasher.HashPassword(usuario, password));

        db.Usuarios.Add(usuario);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            db.Auditoria.Add(new RegistroAuditoria(usuario.Id, "ADMINISTRADOR_INICIAL_CREADO", "USUARIO", usuario.Id,
                JsonSerializer.Serialize(new { usuario.Nombre, usuario.Username, usuario.Email, Rol = NombresDeRol.Administrador })));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when
            (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ResultadoRegistroInicial(false, "usuario-o-email-duplicado");
        }

        return new ResultadoRegistroInicial(
            true,
            "creado",
            new UsuarioAutenticado(usuario.Id, usuario.Nombre, usuario.Username, NombresDeRol.Administrador));
    }
}
