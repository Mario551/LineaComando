using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Describe el resultado de una autenticacion en hilo. El hash de la passkey
/// nunca se incluye en el texto.
/// </summary>
public sealed class EstrategiaRenderizadoAutenticacionMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    public IReadOnlyCollection<string> TiposMensaje { get; } =
        [TipoMensajeConstante.Autenticacion];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        DTOAutenticacionMensaje? autenticacion = mensaje.Autenticacion;
        string estado = autenticacion?.Estado ?? mensaje.Contenido ?? string.Empty;
        return $"Completó la autenticación (estado: {estado})";
    }
}
