namespace PER.Mensajeria.Aplicacion.Contexto;

using PER.Mensajeria.Core.Constante;

public class ArchivoMensajeContexto
{
    public long? IDArchivoMensaje { get; set; }
    public string? NombreArchivo { get; set; }
    public string TipoContenido { get; set; } = string.Empty;
    public long? TamanoBytes { get; set; }
    public string UbicacionArchivo { get; set; } = string.Empty;
    public string ProveedorAlmacenamiento { get; set; } = string.Empty;
    public string? IdentificadorExternoArchivo { get; set; }
    public string EstadoPreparacion { get; set; } = EstadoPreparacionArchivoConstante.NoRequerido;

    /// <summary>
    /// Contenido descargado para el turno actual. Solo se rellena cuando el archivo
    /// acaba de prepararse; no se persiste.
    /// </summary>
    public byte[]? Contenido { get; set; }
}
