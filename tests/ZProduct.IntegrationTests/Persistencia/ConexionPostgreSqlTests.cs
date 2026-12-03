using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using ZProduct.Domain.Seguridad;
using ZProduct.IntegrationTests.Infraestructura;

namespace ZProduct.IntegrationTests.Persistencia;

/// <summary>
/// Pruebas contra la base de datos real. Requieren PostgreSQL en ejecución
/// y la cadena de conexión configurada en User Secrets.
/// </summary>
public class ConexionPostgreSqlTests
{
    [Fact]
    public async Task ConexionReal_ConectaALaBaseZpage_YExisteElEsquemaPos()
    {
        await using var conexion = new NpgsqlConnection(ConfiguracionDePruebas.ObtenerCadenaDeConexion());
        await conexion.OpenAsync();

        var nombreBase = await EjecutarEscalarAsync<string>(conexion, "SELECT current_database();");
        Assert.Equal(ConfiguracionDePruebas.BaseEsperada, nombreBase);

        var existeEsquema = await EjecutarEscalarAsync<bool>(conexion,
            "SELECT EXISTS (SELECT 1 FROM information_schema.schemata WHERE schema_name = 'pos');");
        Assert.True(existeEsquema, "El esquema 'pos' no existe en la base de datos.");
    }

    [Fact]
    public async Task MigracionRF15_CreaLaTablaDeReembolsosEnPos()
    {
        await using var conexion = new NpgsqlConnection(ConfiguracionDePruebas.ObtenerCadenaDeConexion());
        await conexion.OpenAsync();

        var existe = await EjecutarEscalarAsync<bool>(conexion,
            "SELECT to_regclass('pos.reembolsos') IS NOT NULL;");
        Assert.True(existe,
            "No existe pos.reembolsos. En una base existente, ejecuta database/migrations/001_crear_reembolsos.sql antes de probar RF-15.");
    }

    [Fact]
    public async Task ConsultaReal_LeeLosRolesDeLaTablaExistente()
    {
        // Consulta EF Core normal. Si el mapeo de columnas es correcto, EF genera
        // SELECT ... "r"."id" ... sobre pos.roles, sin SQL manual.
        await using var contexto = ConfiguracionDePruebas.CrearContexto();

        var roles = await contexto.Roles
            .AsNoTracking()
            .OrderBy(r => r.Id)
            .ToListAsync();

        // La semilla de zpage.sql inserta estos dos roles.
        Assert.Contains(roles, r => r.Nombre == NombresDeRol.Administrador);
        Assert.Contains(roles, r => r.Nombre == NombresDeRol.Cajero);
    }

    [Fact]
    public async Task Modelo_CoincideConLasColumnasDeLasTablasReales()
    {
        // Compara el modelo de EF Core con information_schema en AMBOS sentidos:
        //  - toda columna mapeada debe existir en PostgreSQL;
        //  - toda columna real de las tablas mapeadas debe estar en el modelo.
        // No se ignora ninguna columna: una diferencia real hace fallar la prueba.
        await using var contexto = ConfiguracionDePruebas.CrearContexto();

        var columnasDelModelo = contexto.Model.GetEntityTypes()
            .SelectMany(tipo => tipo.GetProperties()
                .Select(propiedad => (
                    Esquema: tipo.GetSchema() ?? string.Empty,
                    Tabla: tipo.GetTableName() ?? string.Empty,
                    Columna: propiedad.GetColumnName())))
            .ToHashSet();

        var tablasMapeadas = columnasDelModelo
            .Select(c => (c.Esquema, c.Tabla))
            .ToHashSet();

        var columnasReales = await LeerColumnasDelEsquemaPosAsync();

        // Se comparan todas las tablas que mapea el modelo, incluidas las operaciones e inventario.
        var columnasRealesDeTablasMapeadas = columnasReales
            .Where(c => tablasMapeadas.Contains((c.Esquema, c.Tabla)))
            .ToHashSet();

        var mapeadasSinColumnaReal = columnasDelModelo
            .Where(c => !columnasReales.Contains(c))
            .OrderBy(c => c.Tabla).ThenBy(c => c.Columna)
            .Select(c => $"{c.Esquema}.{c.Tabla}.{c.Columna}")
            .ToList();

        var columnasRealesSinMapear = columnasRealesDeTablasMapeadas
            .Where(c => !columnasDelModelo.Contains(c))
            .OrderBy(c => c.Tabla).ThenBy(c => c.Columna)
            .Select(c => $"{c.Esquema}.{c.Tabla}.{c.Columna}")
            .ToList();

        Assert.Empty(mapeadasSinColumnaReal);
        Assert.Empty(columnasRealesSinMapear);
    }

    private static async Task<HashSet<(string Esquema, string Tabla, string Columna)>> LeerColumnasDelEsquemaPosAsync()
    {
        var columnas = new HashSet<(string Esquema, string Tabla, string Columna)>();

        await using var conexion = new NpgsqlConnection(ConfiguracionDePruebas.ObtenerCadenaDeConexion());
        await conexion.OpenAsync();

        await using var comando = new NpgsqlCommand(
            "SELECT table_schema, table_name, column_name FROM information_schema.columns WHERE table_schema = 'pos';",
            conexion);
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            columnas.Add((lector.GetString(0), lector.GetString(1), lector.GetString(2)));
        }

        return columnas;
    }

    private static async Task<T> EjecutarEscalarAsync<T>(NpgsqlConnection conexion, string sql)
    {
        await using var comando = new NpgsqlCommand(sql, conexion);
        var resultado = await comando.ExecuteScalarAsync();
        return (T)resultado!;
    }
}
