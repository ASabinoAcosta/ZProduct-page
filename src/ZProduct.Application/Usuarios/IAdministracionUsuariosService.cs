namespace ZProduct.Application.Usuarios;

public interface IAdministracionUsuariosService
{
    Task<IReadOnlyList<UsuarioListado>> ListarUsuariosAsync(string? busqueda, bool incluirInactivos, long usuarioActualId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RolDisponible>> ObtenerRolesAsync(long usuarioActualId, CancellationToken cancellationToken = default);
    Task<ResultadoUsuario> GuardarUsuarioAsync(long? id, string nombre, string username, string? email,
        short rolId, string? password, long usuarioActualId, CancellationToken cancellationToken = default);
    Task<ResultadoUsuario> CambiarEstadoUsuarioAsync(long id, bool activo, long usuarioActualId, CancellationToken cancellationToken = default);
}
