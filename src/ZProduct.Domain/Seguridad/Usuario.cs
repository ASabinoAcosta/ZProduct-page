namespace ZProduct.Domain.Seguridad;

/// <summary>Usuario del sistema (tabla pos.usuarios).</summary>
public class Usuario
{
    public long Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public string Username { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public string PasswordHash { get; private set; } = string.Empty;
    public short RolId { get; private set; }
    public Rol? Rol { get; private set; }
    public bool Activo { get; private set; }
    public DateTime? UltimoAcceso { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Usuario()
    {
    }

    public Usuario(string nombre, string username, string passwordHash, short rolId, string? email = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        Nombre = nombre.Trim();
        Username = username.Trim();
        PasswordHash = passwordHash;
        RolId = rolId;
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        Activo = true;
    }

    public void CambiarPasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
    }

    public void ActualizarDatos(string nombre, string username, string? email, short rolId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        if (nombre.Trim().Length > 150) throw new ArgumentOutOfRangeException(nameof(nombre));
        if (username.Trim().Length > 50) throw new ArgumentOutOfRangeException(nameof(username));
        if (email?.Trim().Length > 150) throw new ArgumentOutOfRangeException(nameof(email));
        if (rolId <= 0) throw new ArgumentOutOfRangeException(nameof(rolId));
        if (!string.IsNullOrWhiteSpace(email) && !email.Contains('@'))
            throw new ArgumentException("El correo no tiene un formato válido.", nameof(email));

        Nombre = nombre.Trim();
        Username = username.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        RolId = rolId;
    }

    public void CambiarEstado(bool activo) => Activo = activo;

    public void RegistrarAcceso()
    {
        UltimoAcceso = DateTime.UtcNow;
    }
}
