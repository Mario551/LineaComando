using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Describe una reaccion al mensaje citado. Ya nombra el mensaje citado, por lo
/// que el renderizador no le antepone el prefijo generico.
/// </summary>
public sealed class EstrategiaRenderizadoReaccionMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    public IReadOnlyCollection<string> TiposMensaje { get; } = [TipoMensajeConstante.Reaccion];

    public bool IncluyeCitaPropia => true;

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        string complemento = DescribirCita(mensaje.MensajeReferido);

        if (string.IsNullOrWhiteSpace(mensaje.Contenido))
        {
            return $"Retiró su reacción {complemento}";
        }

        return $"Reaccionó {mensaje.Contenido} {complemento}";
    }

    private static string DescribirCita(MensajeReferidoContexto? referido)
    {
        if (referido is null)
        {
            return "a un mensaje";
        }

        string posesivo = string.Equals(
            referido.Direccion,
            DireccionMensajeConstante.Salida,
            StringComparison.Ordinal)
            ? "tu"
            : "su";

        return $"a {posesivo} mensaje: «{referido.Contenido}»";
    }
}
