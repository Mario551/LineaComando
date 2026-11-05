namespace PER.Mensajeria.Core.Constante;

public static class TipoMensajeConstante
{
    public const string Texto = "texto";
    public const string Imagen = "imagen";
    public const string Audio = "audio";
    public const string Video = "video";
    public const string Documento = "documento";
    public const string Ubicacion = "ubicacion";
    public const string NoSoportado = "no_soportado";
    public const string Contacto = "contacto";
    public const string Reaccion = "reaccion";
    public const string RespuestaInteractiva = "respuesta_interactiva";
    public const string Formulario = "formulario";
    public const string Sticker = "sticker";
    public const string Pedido = "pedido";
    public const string ConfirmacionPago = "confirmacion_pago";
    public const string PermisoLlamada = "permiso_llamada";
    public const string Autenticacion = "autenticacion";
    public const string Botones = "botones";
    public const string Lista = "lista";

    /// <summary>
    /// Catalogo de tipos genericos que el host puede desactivar por configuracion.
    /// </summary>
    public static IReadOnlySet<string> Todos { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        Texto,
        Imagen,
        Audio,
        Video,
        Documento,
        Ubicacion,
        NoSoportado,
        Contacto,
        Reaccion,
        RespuestaInteractiva,
        Formulario,
        Sticker,
        Pedido,
        ConfirmacionPago,
        PermisoLlamada,
        Autenticacion,
        Botones,
        Lista
    };
}
