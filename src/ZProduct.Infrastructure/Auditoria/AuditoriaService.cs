using Microsoft.EntityFrameworkCore;
using ZProduct.Application.Auditoria;
using ZProduct.Domain.Seguridad;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Infrastructure.Auditoria;

/// <summary>Consulta de auditoría de solo lectura, reservada a administradores activos.</summary>
public sealed class AuditoriaService(IDbContextFactory<PosDbContext> contextFactory) : IAuditoriaService
{
    private const int TamanoPagina = 50;

    public async Task<PaginaAuditoria> ListarAsync(
        long usuarioActualId, string? entidad, string? accion, string? usuario, int pagina,
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var esAdministrador = usuarioActualId > 0 && await db.Usuarios.AsNoTracking().AnyAsync(
            u => u.Id == usuarioActualId && u.Activo && u.Rol != null &&
                 u.Rol.Nombre == NombresDeRol.Administrador,
            cancellationToken);

        if (!esAdministrador)
            return new PaginaAuditoria([], 0, 1, TamanoPagina);

        pagina = Math.Max(1, pagina);
        var consulta =
            from registro in db.Auditoria.AsNoTracking()
            join actor in db.Usuarios.AsNoTracking() on registro.UsuarioId equals actor.Id
            select new { Registro = registro, Actor = actor };

        if (!string.IsNullOrWhiteSpace(entidad))
        {
            var valor = entidad.Trim();
            consulta = consulta.Where(x => EF.Functions.ILike(x.Registro.Entidad, $"%{valor}%"));
        }

        if (!string.IsNullOrWhiteSpace(accion))
        {
            var valor = accion.Trim();
            consulta = consulta.Where(x => EF.Functions.ILike(x.Registro.Accion, $"%{valor}%"));
        }

        if (!string.IsNullOrWhiteSpace(usuario))
        {
            var valor = usuario.Trim();
            consulta = consulta.Where(x => EF.Functions.ILike(x.Actor.Nombre, $"%{valor}%") ||
                                           EF.Functions.ILike(x.Actor.Username, $"%{valor}%"));
        }

        var total = await consulta.CountAsync(cancellationToken);
        var totalPaginas = Math.Max(1, (int)Math.Ceiling(total / (double)TamanoPagina));
        pagina = Math.Min(pagina, totalPaginas);
        var filas = await consulta
            .OrderByDescending(x => x.Registro.Fecha)
            .ThenByDescending(x => x.Registro.Id)
            .Skip((pagina - 1) * TamanoPagina)
            .Take(TamanoPagina)
            .Select(x => new
            {
                x.Registro.Id,
                x.Registro.Fecha,
                UsuarioNombre = x.Actor.Nombre,
                Username = x.Actor.Username,
                x.Registro.Accion,
                x.Registro.Entidad,
                x.Registro.EntidadId,
                x.Registro.DatosAntes,
                x.Registro.DatosDespues
            })
            .ToListAsync(cancellationToken);

        var registros = filas.Select(x => new RegistroAuditoriaListado(
            x.Id,
            x.Fecha,
            x.UsuarioNombre,
            x.Username,
            x.Accion,
            x.Entidad,
            x.EntidadId,
            x.DatosAntes?.RootElement.GetRawText(),
            x.DatosDespues?.RootElement.GetRawText())).ToList();

        return new PaginaAuditoria(registros, total, pagina, TamanoPagina);
    }
}
