namespace ZProduct.Application.Catalogo;

public interface ICatalogoService
{
    Task<IReadOnlyList<CategoriaListado>> ListarCategoriasAsync(string? busqueda, bool incluirInactivas, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CategoriaOpcion>> ObtenerCategoriasParaProductoAsync(CancellationToken cancellationToken = default);
    Task<ResultadoCatalogo> GuardarCategoriaAsync(long? id, string nombre, string? descripcion, CancellationToken cancellationToken = default);
    Task<ResultadoCatalogo> CambiarEstadoCategoriaAsync(long id, bool activo, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductoListado>> ListarProductosAsync(string? busqueda, long? categoriaId, bool incluirInactivos, CancellationToken cancellationToken = default);
    Task<ResultadoCatalogo> GuardarProductoAsync(long? id, string sku, string nombre, string? descripcion,
        long categoriaId, decimal costo, decimal precio, decimal stockMinimo, CancellationToken cancellationToken = default);
    Task<ResultadoCatalogo> CambiarEstadoProductoAsync(long id, bool activo, CancellationToken cancellationToken = default);
}
