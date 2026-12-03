using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using ZProduct.Application.Seguridad;

namespace ZProduct.Web.Seguridad;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/auth/login", LoginAsync).AllowAnonymous();
        endpoints.MapPost("/auth/bootstrap", BootstrapAsync).AllowAnonymous();
        endpoints.MapPost("/auth/logout", LogoutAsync).RequireAuthorization();
        return endpoints;
    }

    private static async Task<IResult> LoginAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        IAutenticacionService autenticacion)
    {
        if (!await ValidarAntiforgeryAsync(context, antiforgery))
            return Results.BadRequest("Solicitud no válida. Recarga la página e inténtalo de nuevo.");

        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var username = form["username"].ToString();
        var password = form["password"].ToString();

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            return Results.Redirect("/login?error=required");

        var usuario = await autenticacion.AutenticarAsync(username, password, context.RequestAborted);
        if (usuario is null)
            return Results.Redirect("/login?error=invalid");

        await IniciarSesionAsync(context, usuario);
        return Results.Redirect("/");
    }

    private static async Task<IResult> BootstrapAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        IAutenticacionService autenticacion)
    {
        if (!await ValidarAntiforgeryAsync(context, antiforgery))
            return Results.BadRequest("Solicitud no válida. Recarga la página e inténtalo de nuevo.");

        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var nombre = form["nombre"].ToString();
        var username = form["username"].ToString();
        var email = form["email"].ToString();
        var password = form["password"].ToString();
        var confirmacion = form["confirmPassword"].ToString();

        if (password != confirmacion)
            return Results.Redirect("/setup?error=password-mismatch");

        if (password.Length < 8)
            return Results.Redirect("/setup?error=password-short");

        var resultado = await autenticacion.CrearAdministradorInicialAsync(
            nombre, username, email, password, context.RequestAborted);

        if (!resultado.Exitoso || resultado.Usuario is null)
        {
            if (resultado.Codigo == "ya-existen-usuarios")
                return Results.Redirect("/login?error=already-created");

            var error = resultado.Codigo switch
            {
                "rol-no-encontrado" => "role-missing",
                "usuario-o-email-duplicado" => "duplicate",
                _ => "invalid"
            };
            return Results.Redirect($"/setup?error={error}");
        }

        await IniciarSesionAsync(context, resultado.Usuario);
        return Results.Redirect("/");
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext context, IAntiforgery antiforgery, IAutenticacionService autenticacion)
    {
        if (!await ValidarAntiforgeryAsync(context, antiforgery))
            return Results.BadRequest("Solicitud no válida. Recarga la página e inténtalo de nuevo.");

        if (long.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
        {
            try
            {
                await autenticacion.RegistrarCierreSesionAsync(usuarioId, context.RequestAborted);
            }
            catch
            {
                // El fallo de auditoría no debe impedir cerrar una sesión ya autorizada para finalizar.
            }
        }

        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Redirect("/login");
    }

    private static async Task<bool> ValidarAntiforgeryAsync(HttpContext context, IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(context);
            return true;
        }
        catch (AntiforgeryValidationException)
        {
            return false;
        }
    }

    private static Task IniciarSesionAsync(HttpContext context, UsuarioAutenticado usuario)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.Nombre),
            new("username", usuario.Username),
            new(ClaimTypes.Role, usuario.Rol)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        var properties = new AuthenticationProperties
        {
            IsPersistent = false,
            AllowRefresh = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
        };

        return context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, properties);
    }
}
