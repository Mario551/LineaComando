namespace PER.Mensajeria.Aplicacion.Archivos;

using PER.Mensajeria.Aplicacion.Contexto;

public interface IPrepararArchivosMensajeAplicacion
{
    Task EjecutarAsync(
        IReadOnlyList<MensajeEntranteContexto> mensajes,
        CancellationToken cancellationToken);
}
