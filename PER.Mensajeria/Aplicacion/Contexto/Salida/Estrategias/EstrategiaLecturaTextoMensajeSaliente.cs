using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;

/// <summary>
/// Protocolo de los mensajes de texto: un cuerpo obligatorio y no vacio.
/// </summary>
public sealed class EstrategiaLecturaTextoMensajeSaliente :
    IEstrategiaLecturaMensajeSaliente
{
    public string TipoMensaje => TipoMensajeConstante.Texto;

    public string DescripcionProtocolo =>
        "{\"tipoMensaje\":\"texto\",\"contenido\":\"Hola\"}. "
        + "'contenido' es obligatorio y no puede estar vacio.";

    public ResultadoLecturaMensajeSaliente Leer(JsonElement mensaje)
    {
        string? contenido = JsonMensajeSaliente.LeerTexto(mensaje, "contenido");
        if (string.IsNullOrWhiteSpace(contenido))
        {
            return ResultadoLecturaMensajeSaliente.Invalido(
                "El campo 'contenido' es obligatorio.");
        }

        return ResultadoLecturaMensajeSaliente.Valido(new MensajeSalienteContexto
        {
            TipoMensaje = TipoMensaje,
            Contenido = contenido,
            FechaMensaje = DateTime.Now
        });
    }
}
