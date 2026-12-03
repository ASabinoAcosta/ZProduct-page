using System.Reflection;

namespace ZProduct.Application;

/// <summary>
/// Punto de referencia para localizar el ensamblado desde pruebas.
/// No contiene lógica de negocio.
/// </summary>
public static class AssemblyReference
{
    public static Assembly Assembly => typeof(AssemblyReference).Assembly;
}
