namespace ZProduct.Application.CuentasPorCobrar;

public interface ICuentasPorCobrarService
{
    Task<IReadOnlyList<CuentaPorCobrarListado>> ListarCuentasAsync(string? busqueda, string? estado, long usuarioActualId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AbonoListado>> ListarAbonosAsync(long cuentaId, long usuarioActualId, CancellationToken cancellationToken = default);
    Task<ResultadoAbono> RegistrarAbonoAsync(long cuentaId, decimal monto, string metodoPago,
        string? referencia, long usuarioActualId, CancellationToken cancellationToken = default);
}
