using System.Text.Json;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

public interface ILectorMensajesSalientes
{
    /// <summary>Estrategias registradas menos las desactivadas; texto siempre está.</summary>
    IReadOnlyCollection<string> TiposDisponibles { get; }

    IReadOnlyCollection<string> DescripcionesProtocolo { get; }

    ResultadoLecturaMensajesSalientes Leer(JsonElement raiz);
}
