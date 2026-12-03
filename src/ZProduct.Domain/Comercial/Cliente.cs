namespace ZProduct.Domain.Comercial;

/// <summary>Cliente del negocio (tabla pos.clientes).</summary>
public sealed class Cliente
{
    public long Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public string? Telefono { get; private set; }
    public string? Email { get; private set; }
    public string? Direccion { get; private set; }
    public decimal? LimiteCredito { get; private set; }
    public bool Activo { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Cliente() { }

    public Cliente(string nombre, string? telefono, string? email, string? direccion, decimal? limiteCredito)
    {
        Actualizar(nombre, telefono, email, direccion, limiteCredito);
        Activo = true;
    }

    public void Actualizar(string nombre, string? telefono, string? email, string? direccion, decimal? limiteCredito)
    {
        Nombre = TextoObligatorio(nombre, 150, nameof(nombre));
        Telefono = TextoOpcional(telefono, 30, nameof(telefono));
        Email = TextoOpcional(email, 150, nameof(email));
        if (Email is not null && !Email.Contains('@'))
            throw new ArgumentException("El correo electrónico no tiene un formato válido.", nameof(email));
        Direccion = TextoOpcional(direccion, 255, nameof(direccion));
        if (limiteCredito is < 0 or > 9999999999.99m || (limiteCredito.HasValue && decimal.Round(limiteCredito.Value, 2) != limiteCredito.Value))
            throw new ArgumentOutOfRangeException(nameof(limiteCredito));
        LimiteCredito = limiteCredito;
    }

    public void CambiarEstado(bool activo) => Activo = activo;

    private static string TextoObligatorio(string? value, int max, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max)
            throw new ArgumentException($"El campo {name} es obligatorio y admite hasta {max} caracteres.", name);
        return value.Trim();
    }

    private static string? TextoOpcional(string? value, int max, string name)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = value.Trim();
        if (normalized.Length > max) throw new ArgumentOutOfRangeException(name);
        return normalized;
    }
}
