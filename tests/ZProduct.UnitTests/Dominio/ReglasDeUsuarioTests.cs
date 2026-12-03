using Xunit;
using ZProduct.Domain.Seguridad;

namespace ZProduct.UnitTests.Dominio;

public class ReglasDeUsuarioTests
{
    [Fact]
    public void Usuario_ConUsernameVacio_LanzaExcepcion()
    {
        Assert.Throws<ArgumentException>(() =>
        {
            new Usuario(nombre: "Ana", username: "", passwordHash: "hash", rolId: 1);
        });
    }

    [Fact]
    public void Usuario_SinHash_LanzaExcepcion()
    {
        // Garantiza que nunca se cree un usuario sin contraseña almacenada.
        Assert.Throws<ArgumentException>(() =>
        {
            new Usuario(nombre: "Ana", username: "ana", passwordHash: " ", rolId: 1);
        });
    }
    [Fact]
    public void Usuario_ActualizarDatos_RecortaEspaciosYActualizaRol()
    {
        var usuario = new Usuario("Ana", "ana", "hash", 1);
        usuario.ActualizarDatos(" Ana Pérez ", " anap ", " ana@example.com ", 2);
        Assert.Equal("Ana Pérez", usuario.Nombre);
        Assert.Equal("anap", usuario.Username);
        Assert.Equal("ana@example.com", usuario.Email);
        Assert.Equal((short)2, usuario.RolId);
    }

    [Fact]
    public void Usuario_NoPermiteCorreoSinArroba()
    {
        var usuario = new Usuario("Ana", "ana", "hash", 1);
        Assert.Throws<ArgumentException>(() => usuario.ActualizarDatos("Ana", "ana", "correo-invalido", 1));
    }

}
