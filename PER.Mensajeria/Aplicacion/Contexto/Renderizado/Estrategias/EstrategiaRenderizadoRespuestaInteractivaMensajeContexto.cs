using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Describe la opcion elegida en un mensaje interactivo y, si se resolvio, la
/// pregunta a la que responde. Ya incluye la cita, por lo que el renderizador no
/// antepone el prefijo generico.
/// </summary>
public sealed class EstrategiaRenderizadoRespuestaInteractivaMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    public IReadOnlyCollection<string> TiposMensaje { get; } =
        [TipoMensajeConstante.RespuestaInteractiva];

    public bool IncluyeCitaPropia => true;

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        DTORespuestaInteractivaMensaje? respuesta = mensaje.RespuestaInteractiva;
        if (respuesta is null)
        {
            return mensaje.Contenido;
        }

        string texto = $"Eligió «{DescribirOpcion(respuesta)}» (id: {respuesta.IdentificadorOpcion})";
        string? pregunta = mensaje.MensajeReferido?.Contenido;
        if (!string.IsNullOrWhiteSpace(pregunta))
        {
            texto += $" a la pregunta: «{pregunta}»";
        }

        return texto;
    }

    private static string DescribirOpcion(DTORespuestaInteractivaMensaje respuesta)
    {
        string titulo = string.IsNullOrWhiteSpace(respuesta.TituloOpcion)
            ? respuesta.IdentificadorOpcion
            : respuesta.TituloOpcion;

        return string.IsNullOrWhiteSpace(respuesta.DescripcionOpcion)
            ? titulo
            : $"{titulo} — {respuesta.DescripcionOpcion}";
    }
}
