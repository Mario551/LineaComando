namespace PER.Mensajeria.Aplicacion.Archivos;

using PER.Mensajeria.Aplicacion.Contexto;

/// <summary>
/// Descarga y, si hay almacenamiento, guarda los archivos entrantes pendientes antes
/// de construir el contexto que se envia a la IA.
/// </summary>
public interface IPrepararArchivosMensajeAplicacion
{
    Task EjecutarAsync(
        IReadOnlyList<MensajeEntranteContexto> mensajes,
        CancellationToken cancellationToken);
}
