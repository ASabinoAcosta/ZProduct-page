namespace ZProduct.Application.Comercial;

public sealed record ClienteListado(long Id, string Nombre, string? Telefono, string? Email,
    string? Direccion, decimal? LimiteCredito, decimal SaldoPendiente, bool Activo);

public sealed record ClienteVentaOpcion(long Id, string Nombre, string? Telefono,
    decimal? LimiteCredito, decimal SaldoPendiente);

public sealed record ResultadoCliente(bool Exitoso, string Codigo);

public sealed record ProveedorListado(long Id, string Nombre, string? Contacto, string? Telefono,
    string? Email, bool Activo);

public sealed record ResultadoProveedor(bool Exitoso, string Codigo);
