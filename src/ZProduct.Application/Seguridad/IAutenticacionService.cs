namespace ZProduct.Application.Seguridad;

public sealed record ResultadoRegistroInicial(bool Exitoso, string Codigo, UsuarioAutenticado? Usuario = null);

public interface IAutenticacionService
{
    Task<UsuarioAutenticado?> AutenticarAsync(string username, string password, CancellationToken cancellationToken = default);
    Task<bool> RequiereConfiguracionInicialAsync(CancellationToken cancellationToken = default);
    Task RegistrarCierreSesionAsync(long usuarioId, CancellationToken cancellationToken = default);
    Task<ResultadoRegistroInicial> CrearAdministradorInicialAsync(
        string nombre,
        string username,
        string? email,
        string password,
        CancellationToken cancellationToken = default);
}
