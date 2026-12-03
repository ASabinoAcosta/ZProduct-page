using System.Reflection;

namespace ZProduct.Infrastructure;

/// <summary>
/// Punto de referencia para localizar el ensamblado desde pruebas.
/// EF Core y Npgsql se añadirán en el hito 1.
/// </summary>
public static class AssemblyReference
{
    public static Assembly Assembly => typeof(AssemblyReference).Assembly;
}
