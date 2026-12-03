namespace ZProduct.Domain.Catalogo;

/// <summary>Categoría para clasificar productos (tabla pos.categorias).</summary>
public class Categoria
{
    public long Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Descripcion { get; private set; }
    public bool Activo { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Categoria() { }

    public Categoria(string nombre, string? descripcion = null)
    {
        ValidarNombre(nombre);
        Nombre = nombre.Trim();
        Descripcion = NormalizarDescripcion(descripcion);
        Activo = true;
    }

    public void Actualizar(string nombre, string? descripcion)
    {
        ValidarNombre(nombre);
        Nombre = nombre.Trim();
        Descripcion = NormalizarDescripcion(descripcion);
    }

    public void CambiarEstado(bool activo) => Activo = activo;

    private static void ValidarNombre(string nombre)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        if (nombre.Trim().Length > 100)
            throw new ArgumentOutOfRangeException(nameof(nombre), "El nombre no puede superar 100 caracteres.");
    }

    private static string? NormalizarDescripcion(string? descripcion)
    {
        if (string.IsNullOrWhiteSpace(descripcion)) return null;
        var valor = descripcion.Trim();
        if (valor.Length > 255)
            throw new ArgumentOutOfRangeException(nameof(descripcion), "La descripción no puede superar 255 caracteres.");
        return valor;
    }
}
