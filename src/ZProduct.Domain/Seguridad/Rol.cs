namespace ZProduct.Domain.Seguridad;

/// <summary>
/// Catálogo de roles (tabla pos.roles). Solo se lee desde la aplicación:
/// los roles se gestionan en la base de datos.
/// </summary>
public class Rol
{
    public short Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Descripcion { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
}
