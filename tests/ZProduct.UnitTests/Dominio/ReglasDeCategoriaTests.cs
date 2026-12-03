using Xunit;
using ZProduct.Domain.Catalogo;

namespace ZProduct.UnitTests.Dominio;

public class ReglasDeCategoriaTests
{
    [Fact]
    public void Categoria_Nueva_ComienzaActivaYConNombreRecortado()
    {
        var categoria = new Categoria("  Bebidas  ");
        Assert.Equal("Bebidas", categoria.Nombre);
        Assert.True(categoria.Activo);
    }

    [Fact]
    public void Categoria_Actualizar_CambiaNombreYDescripcion()
    {
        var categoria = new Categoria("Bebidas");
        categoria.Actualizar("  Bebidas frías ", " Jugos y refrescos ");
        Assert.Equal("Bebidas frías", categoria.Nombre);
        Assert.Equal("Jugos y refrescos", categoria.Descripcion);
    }

    [Fact]
    public void Categoria_NoPermiteNombreMayorDe100Caracteres()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Categoria(new string('A', 101)));
    }
}
