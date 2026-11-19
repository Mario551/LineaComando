using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

public interface IEstrategiaLecturaMensajeSaliente
{
    string TipoMensaje { get; }

    /// <summary>Texto listo para el prompt de la IA.</summary>
    string DescripcionProtocolo { get; }

    ResultadoLecturaMensajeSaliente Leer(JsonElement mensaje);
}
