namespace ZProduct.Domain.Comercial;

/// <summary>Proveedor del negocio (tabla pos.proveedores).</summary>
public sealed class Proveedor
{
    public long Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Contacto { get; private set; }
    public string? Telefono { get; private set; }
    public string? Email { get; private set; }
    public bool Activo { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Proveedor() { }

    public Proveedor(string nombre, string? contacto, string? telefono, string? email)
    {
        Actualizar(nombre, contacto, telefono, email);
        Activo = true;
    }

    public void Actualizar(string nombre, string? contacto, string? telefono, string? email)
    {
        Nombre = Obligatorio(nombre, 150, nameof(nombre));
        Contacto = Opcional(contacto, 150, nameof(contacto));
        Telefono = Opcional(telefono, 30, nameof(telefono));
        Email = Opcional(email, 150, nameof(email));
        if (Email is not null && !Email.Contains('@'))
            throw new ArgumentException("El correo electrónico no tiene un formato válido.", nameof(email));
    }

    public void CambiarEstado(bool activo) => Activo = activo;

    private static string Obligatorio(string? value, int max, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max)
            throw new ArgumentException($"El campo {name} es obligatorio y admite hasta {max} caracteres.", name);
        return value.Trim();
    }

    private static string? Opcional(string? value, int max, string name)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = value.Trim();
        if (normalized.Length > max) throw new ArgumentOutOfRangeException(name);
        return normalized;
    }
}
