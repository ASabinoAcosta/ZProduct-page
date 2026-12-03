using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZProduct.Application.Dashboard;
using ZProduct.Application.Catalogo;
using ZProduct.Application.Usuarios;
using ZProduct.Application.Seguridad;
using ZProduct.Domain.Seguridad;
using ZProduct.Infrastructure.Dashboard;
using ZProduct.Infrastructure.Catalogo;
using ZProduct.Infrastructure.Usuarios;
using ZProduct.Infrastructure.Seguridad;
using ZProduct.Application.Operaciones;
using ZProduct.Infrastructure.Operaciones;
using ZProduct.Application.Comercial;
using ZProduct.Application.CuentasPorCobrar;
using ZProduct.Infrastructure.Comercial;
using ZProduct.Infrastructure.CuentasPorCobrar;
using ZProduct.Application.Reportes;
using ZProduct.Application.Auditoria;
using ZProduct.Infrastructure.Reportes;
using ZProduct.Infrastructure.Auditoria;

namespace ZProduct.Infrastructure.Persistencia;

/// <summary>Registro de persistencia y servicios del MVP.</summary>
public static class DependencyInjection
{
    public const string NombreConexion = "DefaultConnection";

    public static IServiceCollection AddPersistencia(this IServiceCollection services, IConfiguration configuration)
    {
        var cadenaDeConexion = configuration.GetConnectionString(NombreConexion);
        if (string.IsNullOrWhiteSpace(cadenaDeConexion))
        {
            throw new InvalidOperationException(
                "Falta ConnectionStrings:DefaultConnection. Configúrala con dotnet user-secrets (ver README, sección 'Configurar la conexión').");
        }

        services.AddDbContextFactory<PosDbContext>(options => options.UseNpgsql(cadenaDeConexion));
        return services;
    }

    public static IServiceCollection AddServiciosZProduct(this IServiceCollection services)
    {
        services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
        services.AddScoped<IAutenticacionService, AutenticacionService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<ICatalogoService, CatalogoService>();
        services.AddScoped<IAdministracionUsuariosService, AdministracionUsuariosService>();
        services.AddScoped<IOperacionesService, OperacionesService>();
        services.AddScoped<IClientesService, ClientesService>();
        services.AddScoped<IProveedoresService, ProveedoresService>();
        services.AddScoped<ICuentasPorCobrarService, CuentasPorCobrarService>();
        services.AddScoped<IReportesService, ReportesService>();
        services.AddScoped<IAuditoriaService, AuditoriaService>();
        return services;
    }
}
