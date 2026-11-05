using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;

/// <summary>
/// Protocolo de los mensajes que eligen un elemento multimedia devuelto por un
/// comando. Aqui solo se valida la forma; la validacion contra el contexto de la
/// conversacion la hace el motor.
/// </summary>
public sealed class EstrategiaLecturaMultimediaMensajeSaliente :
    IEstrategiaLecturaMensajeSaliente
{
    /// <summary>Tipo de mensaje de salida que representa una eleccion multimedia.</summary>
    public const string TipoMensajeMultimedia = "multimedia";

    /// <summary>Longitud maxima del comentario que acompana al medio.</summary>
    public const int LongitudMaximaComentario = 1024;

    public string TipoMensaje => TipoMensajeMultimedia;

    public string DescripcionProtocolo =>
        "{\"tipoMensaje\":\"multimedia\",\"idMultimedia\":\"SKU-123-frontal\","
        + "\"contenido\":\"comentario opcional\"}. "
        + "'idMultimedia' es obligatorio y debe ser uno de los identificadores "
        + "mostrados en un resultado de comando. 'contenido' es opcional y no puede "
        + $"superar los {LongitudMaximaComentario} caracteres.";

    public ResultadoLecturaMensajeSaliente Leer(JsonElement mensaje)
    {
        string? idMultimedia = JsonMensajeSaliente.LeerTexto(mensaje, "idMultimedia");
        if (string.IsNullOrWhiteSpace(idMultimedia))
        {
            return ResultadoLecturaMensajeSaliente.Invalido(
                "El campo 'idMultimedia' es obligatorio.");
        }

        string? contenido = JsonMensajeSaliente.LeerTexto(mensaje, "contenido");
        if (contenido is not null && contenido.Length > LongitudMaximaComentario)
        {
            return ResultadoLecturaMensajeSaliente.Invalido(
                $"El campo 'contenido' no puede superar los {LongitudMaximaComentario} caracteres.");
        }

        return ResultadoLecturaMensajeSaliente.Valido(new MensajeSalienteContexto
        {
            TipoMensaje = TipoMensajeMultimedia,
            Contenido = contenido,
            IdentificadorMultimedia = idMultimedia,
            ComentarioMultimedia = contenido,
            FechaMensaje = DateTime.Now
        });
    }
}
