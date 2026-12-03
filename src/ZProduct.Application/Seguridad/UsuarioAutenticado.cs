namespace ZProduct.Application.Seguridad;

/// <summary>Identidad mínima necesaria para crear la sesión web.</summary>
public sealed record UsuarioAutenticado(long Id, string Nombre, string Username, string Rol);
