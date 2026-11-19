using PER.Comandos.LineaComandos.Migraciones;

namespace PER.Comandos.LineaComandos.Migraciones.Herramienta;

public enum TipoAnalisisArgumentos
{
    Ejecutar,

    Ayuda,

    Error
}

public sealed record OpcionesMigrador(
    MotorBaseDatosLineaComando Motor,
    string CadenaConexion,
    string Esquema,
    bool Verificar);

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

    public OpcionesMigrador? Opciones { get; }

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
