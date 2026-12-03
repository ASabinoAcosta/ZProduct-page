namespace ZProduct.Application.Catalogo;

public sealed record CategoriaListado(
    long Id,
    string Nombre,
    string? Descripcion,
    bool Activo,
    int ProductosActivos);

public sealed record CategoriaOpcion(long Id, string Nombre, bool Activo);

public sealed record ProductoListado(
    long Id,
    string Sku,
    string Nombre,
    string? Descripcion,
    long CategoriaId,
    string CategoriaNombre,
    decimal Costo,
    decimal Precio,
    decimal Existencia,
    decimal StockMinimo,
    bool Activo);

public sealed record ResultadoCatalogo(bool Exitoso, string Codigo);
