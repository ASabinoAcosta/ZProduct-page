namespace ZProduct.Application.Auditoria;

public interface IAuditoriaService
{
    Task<PaginaAuditoria> ListarAsync(
        long usuarioActualId, string? entidad, string? accion, string? usuario, int pagina,
        CancellationToken cancellationToken = default);
}
