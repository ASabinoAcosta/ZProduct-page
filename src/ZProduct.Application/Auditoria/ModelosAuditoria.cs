namespace ZProduct.Application.Auditoria;

public sealed record RegistroAuditoriaListado(
    long Id, DateTime Fecha, string UsuarioNombre, string Username, string Accion,
    string Entidad, long? EntidadId, string? DatosAntesJson, string? DatosDespuesJson);

public sealed record PaginaAuditoria(
    IReadOnlyList<RegistroAuditoriaListado> Registros, int Total, int Pagina, int Tamano);
