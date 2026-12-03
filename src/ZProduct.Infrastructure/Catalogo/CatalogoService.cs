using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZProduct.Application.Catalogo;
using ZProduct.Domain.Catalogo;
using ZProduct.Infrastructure.Persistencia;

namespace ZProduct.Infrastructure.Catalogo;

public sealed class CatalogoService(IDbContextFactory<PosDbContext> contextFactory) : ICatalogoService
{
    public async Task<IReadOnlyList<CategoriaListado>> ListarCategoriasAsync(
        string? busqueda, bool incluirInactivas, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Categorias.AsNoTracking();
        if (!incluirInactivas) query = query.Where(c => c.Activo);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim();
            query = query.Where(c => EF.Functions.ILike(c.Nombre, $"%{termino}%") ||
                                     (c.Descripcion != null && EF.Functions.ILike(c.Descripcion, $"%{termino}%")));
        }

        var filas = await query.OrderBy(c => c.Nombre)
            .Select(c => new { c.Id, c.Nombre, c.Descripcion, c.Activo })
            .ToListAsync(cancellationToken);
        var ids = filas.Select(c => c.Id).ToArray();
        var conteos = await db.Productos.AsNoTracking()
            .Where(p => ids.Contains(p.CategoriaId) && p.Activo)
            .GroupBy(p => p.CategoriaId)
            .Select(g => new { CategoriaId = g.Key, Total = g.Count() })
            .ToDictionaryAsync(g => g.CategoriaId, g => g.Total, cancellationToken);

        return filas.Select(c => new CategoriaListado(c.Id, c.Nombre, c.Descripcion,
            c.Activo, conteos.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task<IReadOnlyList<CategoriaOpcion>> ObtenerCategoriasParaProductoAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Categorias.AsNoTracking()
            .OrderBy(c => c.Nombre)
            .Select(c => new CategoriaOpcion(c.Id, c.Nombre, c.Activo))
            .ToListAsync(cancellationToken);
    }

    public async Task<ResultadoCatalogo> GuardarCategoriaAsync(
        long? id, string nombre, string? descripcion, CancellationToken cancellationToken = default)
    {
        nombre = nombre?.Trim() ?? string.Empty;
        descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 100 || descripcion?.Length > 255)
            return new(false, "datos-invalidos");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        Categoria? categoria;
        try
        {
            if (id.HasValue)
            {
                categoria = await db.Categorias.SingleOrDefaultAsync(c => c.Id == id.Value, cancellationToken);
                if (categoria is null) return new(false, "no-encontrada");
                categoria.Actualizar(nombre, descripcion);
            }
            else
            {
                categoria = new Categoria(nombre, descripcion);
                db.Categorias.Add(categoria);
            }

            await db.SaveChangesAsync(cancellationToken);
            return new(true, id.HasValue ? "actualizada" : "creada");
        }
        catch (DbUpdateException ex) when (EsViolacionUnica(ex))
        {
            return new(false, "nombre-duplicado");
        }
        catch (ArgumentException)
        {
            return new(false, "datos-invalidos");
        }
    }

    public async Task<ResultadoCatalogo> CambiarEstadoCategoriaAsync(
        long id, bool activo, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var categoria = await db.Categorias.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (categoria is null) return new(false, "no-encontrada");

        if (!activo && await db.Productos.AnyAsync(p => p.CategoriaId == id && p.Activo, cancellationToken))
            return new(false, "categoria-con-productos-activos");

        categoria.CambiarEstado(activo);
        await db.SaveChangesAsync(cancellationToken);
        return new(true, activo ? "reactivada" : "desactivada");
    }

    public async Task<IReadOnlyList<ProductoListado>> ListarProductosAsync(
        string? busqueda, long? categoriaId, bool incluirInactivos, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Productos.AsNoTracking().Include(p => p.Categoria).AsQueryable();
        if (!incluirInactivos) query = query.Where(p => p.Activo);
        if (categoriaId.HasValue && categoriaId.Value > 0)
            query = query.Where(p => p.CategoriaId == categoriaId.Value);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim();
            query = query.Where(p => EF.Functions.ILike(p.Nombre, $"%{termino}%") ||
                                     EF.Functions.ILike(p.Sku, $"%{termino}%") ||
                                     (p.Descripcion != null && EF.Functions.ILike(p.Descripcion, $"%{termino}%")));
        }

        return await query.OrderBy(p => p.Nombre)
            .Select(p => new ProductoListado(p.Id, p.Sku, p.Nombre, p.Descripcion,
                p.CategoriaId, p.Categoria!.Nombre, p.Costo, p.Precio,
                p.Existencia, p.StockMinimo, p.Activo))
            .ToListAsync(cancellationToken);
    }

    public async Task<ResultadoCatalogo> GuardarProductoAsync(
        long? id, string sku, string nombre, string? descripcion, long categoriaId,
        decimal costo, decimal precio, decimal stockMinimo, CancellationToken cancellationToken = default)
    {
        sku = sku?.Trim() ?? string.Empty;
        nombre = nombre?.Trim() ?? string.Empty;
        descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        if (string.IsNullOrWhiteSpace(sku) || sku.Length > 50 ||
            string.IsNullOrWhiteSpace(nombre) || nombre.Length > 150 ||
            descripcion?.Length > 10000 || categoriaId <= 0 ||
            !DecimalValido(costo, 2, 9999999999.99m) ||
            !DecimalValido(precio, 2, 9999999999.99m) ||
            !DecimalValido(stockMinimo, 3, 999999999.999m))
            return new(false, "datos-invalidos");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var categoria = await db.Categorias.SingleOrDefaultAsync(c => c.Id == categoriaId, cancellationToken);
        if (categoria is null) return new(false, "categoria-no-encontrada");
        if (!categoria.Activo && !id.HasValue)
            return new(false, "categoria-inactiva");

        try
        {
            if (id.HasValue)
            {
                var producto = await db.Productos.SingleOrDefaultAsync(p => p.Id == id.Value, cancellationToken);
                if (producto is null) return new(false, "no-encontrado");
                if (!categoria.Activo && producto.CategoriaId != categoriaId)
                    return new(false, "categoria-inactiva");

                producto.Actualizar(sku, nombre, categoriaId, costo, precio, stockMinimo, descripcion);
            }
            else
            {
                db.Productos.Add(new Producto(sku, nombre, categoriaId, costo, precio,
                    stockMinimo, impuestoId: null, descripcion: descripcion));
            }

            await db.SaveChangesAsync(cancellationToken);
            return new(true, id.HasValue ? "actualizado" : "creado");
        }
        catch (DbUpdateException ex) when (EsViolacionUnica(ex))
        {
            return new(false, "sku-duplicado");
        }
        catch (ArgumentException)
        {
            return new(false, "datos-invalidos");
        }
    }

    public async Task<ResultadoCatalogo> CambiarEstadoProductoAsync(
        long id, bool activo, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var producto = await db.Productos.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (producto is null) return new(false, "no-encontrado");
        if (activo && !await db.Categorias.AnyAsync(c => c.Id == producto.CategoriaId && c.Activo, cancellationToken))
            return new(false, "categoria-inactiva");
        producto.CambiarEstado(activo);
        await db.SaveChangesAsync(cancellationToken);
        return new(true, activo ? "reactivado" : "desactivado");
    }

    private static bool DecimalValido(decimal valor, int decimales, decimal maximo)
        => valor >= 0 && valor <= maximo && decimal.Round(valor, decimales) == valor;

    private static bool EsViolacionUnica(DbUpdateException exception)
        => exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
