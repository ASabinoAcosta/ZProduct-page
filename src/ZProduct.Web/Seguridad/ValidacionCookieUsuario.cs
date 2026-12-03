using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Web.Seguridad;

/// <summary>
/// Revalida el estado y el rol del usuario al autenticar una solicitud con cookie.
/// Así, una cuenta desactivada o cuyo rol cambió no conserva indefinidamente permisos antiguos.
/// </summary>
public sealed class ValidacionCookieUsuario(IDbContextFactory<PosDbContext> contextFactory)
    : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        var idTexto = principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!long.TryParse(idTexto, out var usuarioId))
        {
            await RechazarAsync(context);
            return;
        }

        await using var db = await contextFactory.CreateDbContextAsync(context.HttpContext.RequestAborted);
        var usuario = await db.Usuarios.AsNoTracking()
            .Include(u => u.Rol)
            .SingleOrDefaultAsync(u => u.Id == usuarioId, context.HttpContext.RequestAborted);

        if (usuario is null || !usuario.Activo || usuario.Rol is null)
        {
            await RechazarAsync(context);
            return;
        }

        var nombreAnterior = principal?.FindFirst(ClaimTypes.Name)?.Value;
        var rolAnterior = principal?.FindFirst(ClaimTypes.Role)?.Value;
        var usernameAnterior = principal?.FindFirst("username")?.Value;
        if (nombreAnterior != usuario.Nombre || rolAnterior != usuario.Rol.Nombre || usernameAnterior != usuario.Username)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
                new(ClaimTypes.Name, usuario.Nombre),
                new("username", usuario.Username),
                new(ClaimTypes.Role, usuario.Rol.Nombre)
            };
            var identidad = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            context.ReplacePrincipal(new ClaimsPrincipal(identidad));
            context.ShouldRenew = true;
        }
    }

    private static async Task RechazarAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
