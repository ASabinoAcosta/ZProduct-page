using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.IntegrationTests.Infraestructura;

/// <summary>
/// Lee la cadena de conexión local. Nunca contiene credenciales: estas viven
/// en User Secrets (o variables de entorno) fuera del repositorio.
/// </summary>
internal static class ConfiguracionDePruebas
{
    /// <summary>Mismo valor que UserSecretsId de ZProduct.Web: comparten el mismo almacén local.</summary>
    internal const string UserSecretsId = "5389a045-6d10-4be0-a1f1-a6845087bdfd";

    internal const string BaseEsperada = "zpage";
    internal const string EsquemaEsperado = "pos";

    internal static string ObtenerCadenaDeConexion()
    {
        var configuracion = new ConfigurationBuilder()
            .AddUserSecrets(UserSecretsId)
            .AddEnvironmentVariables()
            .Build();

        var cadena = configuracion.GetConnectionString(DependencyInjection.NombreConexion);

        if (string.IsNullOrWhiteSpace(cadena))
        {
            throw new InvalidOperationException(
                "No se encontró ConnectionStrings:DefaultConnection. " +
                "Configúrala con dotnet user-secrets (ver README, sección 'Configurar la conexión').");
        }

        return cadena;
    }

    internal static PosDbContext CrearContexto()
    {
        var opciones = new DbContextOptionsBuilder<PosDbContext>()
            .UseNpgsql(ObtenerCadenaDeConexion())
            .Options;

        return new PosDbContext(opciones);
    }
}
