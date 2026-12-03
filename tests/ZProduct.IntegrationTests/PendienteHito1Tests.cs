using Xunit;

namespace ZProduct.IntegrationTests;

/// <summary>
/// Marcador del hito 1. Se omite a propósito: no es una prueba ejecutada.
/// Se sustituirá por la prueba real de conexión a PostgreSQL.
/// </summary>
public class PendienteHito1Tests
{
    [Fact(Skip = "Hito 1: requiere PostgreSQL y EF Core. No es una prueba ejecutada.")]
    public void ConexionAPostgreSQL_Responde()
    {
    }
}
