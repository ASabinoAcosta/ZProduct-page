namespace ZProduct.Application.Usuarios;

public sealed record UsuarioListado(
    long Id,
    string Nombre,
    string Username,
    string? Email,
    short RolId,
    string RolNombre,
    bool Activo,
    DateTime? UltimoAcceso);

public sealed record RolDisponible(short Id, string Nombre);

public sealed record ResultadoUsuario(bool Exitoso, string Codigo);
