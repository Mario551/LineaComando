namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado;

public interface IEstrategiaRenderizadoMensajeContexto
{
    IReadOnlyCollection<string> TiposMensaje { get; }

    /// <summary>Si es true, el renderizador no antepone el prefijo de la cita.</summary>
    bool IncluyeCitaPropia => false;

    string? Renderizar(MensajeEntranteContexto mensaje);
}
