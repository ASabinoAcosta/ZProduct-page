using System.Reflection;
using Xunit;

namespace ZProduct.UnitTests.Arquitectura;

/// <summary>
/// Protege la regla de dependencias del plan (sección 7.1).
/// Si alguien añade una referencia prohibida, estas pruebas fallan.
/// </summary>
public class ReglasDeDependenciasTests
{
    private static readonly string[] TecnologiasDeInfraestructura =
    {
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "Microsoft.AspNetCore"
    };

    [Fact]
    public void Dominio_NoDependeDeTecnologiasDeInfraestructura()
    {
        var referencias = NombresDeReferencias(typeof(ZProduct.Domain.AssemblyReference).Assembly);

        var infracciones = referencias
            .Where(nombre => TecnologiasDeInfraestructura.Any(prefijo => nombre.StartsWith(prefijo, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(infracciones);
    }

    [Fact]
    public void Dominio_NoDependeDeAplicacion()
    {
        var referencias = NombresDeReferencias(typeof(ZProduct.Domain.AssemblyReference).Assembly);

        Assert.DoesNotContain("ZProduct.Application", referencias);
    }

    [Fact]
    public void Aplicacion_NoDependeDeInfraestructuraNiDeWeb()
    {
        var referencias = NombresDeReferencias(typeof(ZProduct.Application.AssemblyReference).Assembly);

        Assert.DoesNotContain("ZProduct.Infrastructure", referencias);
        Assert.DoesNotContain("ZProduct.Web", referencias);
    }

    private static IReadOnlyList<string> NombresDeReferencias(Assembly ensamblado) =>
        ensamblado.GetReferencedAssemblies()
                  .Select(nombre => nombre.Name ?? string.Empty)
                  .ToList();
}
