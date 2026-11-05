using System.Text;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida;

/// <summary>
/// Construye la seccion del prompt de sistema que enumera los tipos de mensaje
/// de salida disponibles y el protocolo de cada uno.
/// </summary>
public static class GeneradorProtocoloTiposMensajeSalida
{
    public const string Titulo = "TIPOS DE MENSAJE DISPONIBLES";
    public const string Encabezado =
        "Cada elemento de \"mensajes\" tiene un \"tipoMensaje\" de esta lista. "
        + "Puedes enviar varios mensajes, de distintos tipos, en orden.";
    public const string Cierre =
        "Si un mensaje no cumple su forma o sus límites, recibirás los errores "
        + "y deberás corregirlo.";

    /// <summary>
    /// Seccion completa. Toma los tipos y sus descripciones del lector, de modo
    /// que una estrategia registrada por el host aparece sin cambios.
    /// </summary>
    public static string Crear(ILectorMensajesSalientes lector)
    {
        ArgumentNullException.ThrowIfNull(lector);
        return Crear(lector.TiposDisponibles, lector.DescripcionesProtocolo);
    }

    public static string Crear(
        IReadOnlyCollection<string> tiposDisponibles,
        IReadOnlyCollection<string> descripcionesProtocolo)
    {
        ArgumentNullException.ThrowIfNull(tiposDisponibles);
        ArgumentNullException.ThrowIfNull(descripcionesProtocolo);

        if (tiposDisponibles.Count != descripcionesProtocolo.Count)
        {
            throw new InvalidOperationException(
                "Cada tipo de mensaje disponible debe tener una descripcion de protocolo.");
        }

        StringBuilder seccion = new();
        seccion.Append(Titulo).Append('\n');
        seccion.Append(Encabezado).Append('\n');

        using IEnumerator<string> tipos = tiposDisponibles.GetEnumerator();
        using IEnumerator<string> descripciones = descripcionesProtocolo.GetEnumerator();
        while (tipos.MoveNext() && descripciones.MoveNext())
        {
            seccion.Append("- ")
                .Append(tipos.Current)
                .Append(": ")
                .Append(descripciones.Current)
                .Append('\n');
        }

        seccion.Append(Cierre);
        return seccion.ToString();
    }
}
