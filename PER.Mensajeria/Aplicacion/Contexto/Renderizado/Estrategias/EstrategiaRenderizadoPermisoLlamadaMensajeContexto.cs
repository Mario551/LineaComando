using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Describe la respuesta al permiso de llamada.
/// </summary>
public sealed class EstrategiaRenderizadoPermisoLlamadaMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    private const string Aceptar = "accept";
    private const string Rechazar = "reject";

    public IReadOnlyCollection<string> TiposMensaje { get; } =
        [TipoMensajeConstante.PermisoLlamada];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        DTOPermisoLlamadaMensaje? permiso = mensaje.PermisoLlamada;
        string respuesta = permiso?.Respuesta ?? mensaje.Contenido ?? string.Empty;

        if (string.Equals(respuesta, Aceptar, StringComparison.OrdinalIgnoreCase))
        {
            return permiso?.FechaExpiracion.HasValue == true
                ? $"Aceptó que le llamemos hasta "
                    + FormatoRenderizadoMensajeContexto.Fecha(permiso.FechaExpiracion.Value)
                : "Aceptó que le llamemos";
        }

        if (string.Equals(respuesta, Rechazar, StringComparison.OrdinalIgnoreCase))
        {
            return "Rechazó que le llamemos";
        }

        return $"Respondió «{respuesta}» al permiso de llamada";
    }
}
