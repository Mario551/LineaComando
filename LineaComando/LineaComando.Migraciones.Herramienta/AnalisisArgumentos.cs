using PER.Comandos.LineaComandos.Migraciones;

namespace PER.Comandos.LineaComandos.Migraciones.Herramienta;

/// <summary>Resultado del análisis de los argumentos de la línea de comandos.</summary>
public enum TipoAnalisisArgumentos
{
    /// <summary>Los argumentos son válidos y hay que ejecutar la herramienta.</summary>
    Ejecutar,

    /// <summary>Se solicitó la ayuda (<c>--help</c> o <c>-h</c>).</summary>
    Ayuda,

    /// <summary>Los argumentos no son válidos.</summary>
    Error
}

/// <summary>Opciones ya validadas de una ejecución de <c>lineacomando-migrador</c>.</summary>
public sealed record OpcionesMigrador(
    MotorBaseDatosLineaComando Motor,
    string CadenaConexion,
    string Esquema,
    bool Verificar);

/// <summary>Resultado de analizar los argumentos: ejecutar, mostrar la ayuda o informar de un error.</summary>
public sealed class AnalisisArgumentos
{
    private AnalisisArgumentos(
        TipoAnalisisArgumentos tipo,
        OpcionesMigrador? opciones,
        string? mensajeError)
    {
        Tipo = tipo;
        Opciones = opciones;
        MensajeError = mensajeError;
    }

    public TipoAnalisisArgumentos Tipo { get; }

    /// <summary>Opciones validadas; solo no es <c>null</c> cuando <see cref="Tipo"/> es <see cref="TipoAnalisisArgumentos.Ejecutar"/>.</summary>
    public OpcionesMigrador? Opciones { get; }

    /// <summary>Descripción del problema; solo no es <c>null</c> cuando <see cref="Tipo"/> es <see cref="TipoAnalisisArgumentos.Error"/>.</summary>
    public string? MensajeError { get; }

    public static AnalisisArgumentos ParaEjecutar(OpcionesMigrador opciones)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        return new AnalisisArgumentos(TipoAnalisisArgumentos.Ejecutar, opciones, null);
    }

    public static AnalisisArgumentos DeAyuda()
    {
        return new AnalisisArgumentos(TipoAnalisisArgumentos.Ayuda, null, null);
    }

    public static AnalisisArgumentos DeError(string mensajeError)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mensajeError);
        return new AnalisisArgumentos(TipoAnalisisArgumentos.Error, null, mensajeError);
    }
}
