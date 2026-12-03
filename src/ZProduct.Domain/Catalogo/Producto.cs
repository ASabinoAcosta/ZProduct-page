namespace ZProduct.Domain.Catalogo;

/// <summary>
/// Producto del catálogo (tabla pos.productos).
/// La existencia se conserva como valor de solo lectura en el catálogo: sus cambios
/// deben registrarse mediante movimientos de inventario, no desde el formulario del producto.
/// </summary>
public class Producto
{
    public long Id { get; private set; }
    public string Sku { get; private set; } = string.Empty;
    public string Nombre { get; private set; } = string.Empty;
    public string? Descripcion { get; private set; }
    public long CategoriaId { get; private set; }
    public Categoria? Categoria { get; private set; }
    public short? ImpuestoId { get; private set; }
    public decimal Costo { get; private set; }
    public decimal Precio { get; private set; }
    public decimal Existencia { get; private set; }
    public decimal StockMinimo { get; private set; }
    public bool Activo { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Producto() { }

    public Producto(string sku, string nombre, long categoriaId, decimal costo, decimal precio,
        decimal stockMinimo, short? impuestoId = null, string? descripcion = null)
    {
        ValidarDatos(sku, nombre, categoriaId, costo, precio, stockMinimo, descripcion);
        Sku = sku.Trim();
        Nombre = nombre.Trim();
        Descripcion = NormalizarDescripcion(descripcion);
        CategoriaId = categoriaId;
        ImpuestoId = impuestoId;
        Costo = costo;
        Precio = precio;
        StockMinimo = stockMinimo;
        Existencia = 0m;
        Activo = true;
    }

    public void Actualizar(string sku, string nombre, long categoriaId, decimal costo,
        decimal precio, decimal stockMinimo, string? descripcion)
    {
        ValidarDatos(sku, nombre, categoriaId, costo, precio, stockMinimo, descripcion);
        Sku = sku.Trim();
        Nombre = nombre.Trim();
        Descripcion = NormalizarDescripcion(descripcion);
        CategoriaId = categoriaId;
        Costo = costo;
        Precio = precio;
        StockMinimo = stockMinimo;
    }

    public void CambiarEstado(bool activo) => Activo = activo;

    /// <summary>Registra una entrada de inventario. La operación debe ejecutarse dentro de una transacción.</summary>
    public void RegistrarEntrada(decimal cantidad)
    {
        ValidarCantidadMovimiento(cantidad);
        var nuevaExistencia = Existencia + cantidad;
        if (nuevaExistencia > 999999999.999m)
            throw new ArgumentOutOfRangeException(nameof(cantidad), "La existencia excede el máximo permitido.");
        Existencia = nuevaExistencia;
    }

    /// <summary>Registra una salida sin permitir inventario negativo.</summary>
    public void RegistrarSalida(decimal cantidad)
    {
        ValidarCantidadMovimiento(cantidad);
        if (cantidad > Existencia)
            throw new InvalidOperationException("La cantidad solicitada supera la existencia disponible.");
        Existencia -= cantidad;
    }

    private static void ValidarCantidadMovimiento(decimal cantidad)
    {
        if (cantidad <= 0 || cantidad > 999999999.999m || decimal.Round(cantidad, 3) != cantidad)
            throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser positiva y admitir hasta tres decimales.");
    }

    private static void ValidarDatos(string sku, string nombre, long categoriaId,
        decimal costo, decimal precio, decimal stockMinimo, string? descripcion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        if (sku.Trim().Length > 50) throw new ArgumentOutOfRangeException(nameof(sku));
        if (nombre.Trim().Length > 150) throw new ArgumentOutOfRangeException(nameof(nombre));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(categoriaId);
        ValidarDecimal(costo, 2, nameof(costo));
        ValidarDecimal(precio, 2, nameof(precio));
        ValidarDecimal(stockMinimo, 3, nameof(stockMinimo));
        if (descripcion?.Length > 10000) throw new ArgumentOutOfRangeException(nameof(descripcion));
    }

    private static void ValidarDecimal(decimal valor, int decimales, string parametro)
    {
        if (valor < 0) throw new ArgumentOutOfRangeException(parametro, "El valor no puede ser negativo.");
        var maximo = decimales == 2 ? 9999999999.99m : 999999999.999m;
        if (valor > maximo) throw new ArgumentOutOfRangeException(parametro, "El valor excede el máximo permitido.");
        if (decimal.Round(valor, decimales) != valor)
            throw new ArgumentOutOfRangeException(parametro, $"El valor admite hasta {decimales} decimales.");
    }

    private static string? NormalizarDescripcion(string? descripcion)
        => string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
}
