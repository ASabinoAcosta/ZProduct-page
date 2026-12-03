using System.Text.Json;
using System.Net;

namespace ZProduct.Domain.Auditoria;

/// <summary>Registro append-only para operaciones relevantes del sistema.</summary>
public class RegistroAuditoria
{
    public long Id { get; private set; }
    public long UsuarioId { get; private set; }
    public string Accion { get; private set; } = string.Empty;
    public string Entidad { get; private set; } = string.Empty;
    public long? EntidadId { get; private set; }
    public JsonDocument? DatosAntes { get; private set; }
    public JsonDocument? DatosDespues { get; private set; }
    public IPAddress? Ip { get; private set; }
    public DateTime Fecha { get; private set; }

    private RegistroAuditoria() { }

    public RegistroAuditoria(long usuarioId, string accion, string entidad, long? entidadId,
        string? datosDespuesJson, string? datosAntesJson = null)
    {
        if (usuarioId <= 0) throw new ArgumentOutOfRangeException(nameof(usuarioId));
        Accion = Limitar(accion, 50, nameof(accion));
        Entidad = Limitar(entidad, 50, nameof(entidad));
        UsuarioId = usuarioId;
        EntidadId = entidadId;
        DatosAntes = string.IsNullOrWhiteSpace(datosAntesJson) ? null : JsonDocument.Parse(datosAntesJson);
        DatosDespues = string.IsNullOrWhiteSpace(datosDespuesJson) ? null : JsonDocument.Parse(datosDespuesJson);
        Fecha = DateTime.UtcNow;
    }

    private static string Limitar(string valor, int maximo, string nombre)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(valor);
        valor = valor.Trim();
        if (valor.Length > maximo) throw new ArgumentOutOfRangeException(nombre);
        return valor;
    }
}
