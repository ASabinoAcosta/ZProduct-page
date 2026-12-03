namespace ZProduct.Application.Comercial;

public interface IProveedoresService
{
    Task<IReadOnlyList<ProveedorListado>> ListarProveedoresAsync(string? busqueda, bool incluirInactivos, long usuarioActualId, CancellationToken cancellationToken = default);
    Task<ResultadoProveedor> GuardarProveedorAsync(long? id, string nombre, string? contacto, string? telefono,
        string? email, long usuarioActualId, CancellationToken cancellationToken = default);
    Task<ResultadoProveedor> CambiarEstadoProveedorAsync(long id, bool activo, long usuarioActualId, CancellationToken cancellationToken = default);
}
