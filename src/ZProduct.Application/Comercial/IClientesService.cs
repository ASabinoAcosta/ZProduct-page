namespace ZProduct.Application.Comercial;

public interface IClientesService
{
    Task<IReadOnlyList<ClienteListado>> ListarClientesAsync(string? busqueda, bool incluirInactivos, long usuarioActualId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ClienteVentaOpcion>> ListarClientesParaVentaAsync(long usuarioActualId, CancellationToken cancellationToken = default);
    Task<ResultadoCliente> GuardarClienteAsync(long? id, string nombre, string? telefono, string? email,
        string? direccion, decimal? limiteCredito, long usuarioActualId, CancellationToken cancellationToken = default);
    Task<ResultadoCliente> CambiarEstadoClienteAsync(long id, bool activo, long usuarioActualId, CancellationToken cancellationToken = default);
}
