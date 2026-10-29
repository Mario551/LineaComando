using PER.Comandos.LineaComandos.Migraciones;

namespace PER.Comandos.LineaComandos.Migraciones.Herramienta;

/// <summary>
/// Analiza los argumentos de <c>lineacomando-migrador</c> sin tocar la base de datos.
/// </summary>
public static class AnalizadorArgumentos
{
    public const string OpcionProveedor = "--proveedor";
    public const string OpcionConexion = "--conexion";
    public const string OpcionEsquema = "--esquema";
    public const string OpcionVerificar = "--verificar";
    public const string OpcionAyuda = "--help";
    public const string OpcionAyudaCorta = "-h";

    /// <summary>
    /// Interpreta los argumentos. Si aparece <c>--help</c> o <c>-h</c> antes de cualquier
    /// error, se devuelve la ayuda; cualquier opción desconocida o incompleta hace que el
    /// análisis falle.
    /// </summary>
    public static AnalisisArgumentos Analizar(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        string? proveedor = null;
        string? conexion = null;
        string? esquema = null;
        var verificar = false;

        for (var i = 0; i < args.Count; i++)
        {
            var argumento = args[i];

            switch (argumento)
            {
                case OpcionAyuda:
                case OpcionAyudaCorta:
                    return AnalisisArgumentos.DeAyuda();

                case OpcionVerificar:
                    verificar = true;
                    break;

                case OpcionProveedor:
                    if (!TryTomarValor(args, ref i, argumento, out proveedor, out var errorProveedor))
                        return AnalisisArgumentos.DeError(errorProveedor);
                    break;

                case OpcionConexion:
                    if (!TryTomarValor(args, ref i, argumento, out conexion, out var errorConexion))
                        return AnalisisArgumentos.DeError(errorConexion);
                    break;

                case OpcionEsquema:
                    if (!TryTomarValor(args, ref i, argumento, out esquema, out var errorEsquema))
                        return AnalisisArgumentos.DeError(errorEsquema);
                    break;

                default:
                    return AnalisisArgumentos.DeError($"Opción desconocida: '{argumento}'.");
            }
        }

        var faltantes = new List<string>();

        if (proveedor is null)
            faltantes.Add(OpcionProveedor);

        if (conexion is null)
            faltantes.Add(OpcionConexion);

        if (esquema is null)
            faltantes.Add(OpcionEsquema);

        if (faltantes.Count > 0)
        {
            return AnalisisArgumentos.DeError(
                $"Faltan opciones obligatorias: {string.Join(", ", faltantes)}.");
        }

        if (!TryInterpretarProveedor(proveedor!, out var motor))
        {
            return AnalisisArgumentos.DeError(
                $"Proveedor desconocido: '{proveedor}'. Los valores admitidos son 'postgresql' y 'sqlserver'.");
        }

        if (!EsquemaValido(esquema!, out var errorEsquemaInvalido))
            return AnalisisArgumentos.DeError(errorEsquemaInvalido);

        return AnalisisArgumentos.ParaEjecutar(
            new OpcionesMigrador(motor, conexion!, esquema!, verificar));
    }

    /// <summary>
    /// Un esquema válido empieza por letra o guion bajo y sigue con letras, dígitos o
    /// guiones bajos. Es la misma regla que aplica <see cref="MigradorLineaComando"/>.
    /// </summary>
    public static bool EsquemaValido(string esquema)
    {
        return EsquemaValido(esquema, out _);
    }

    private static bool EsquemaValido(string esquema, out string error)
    {
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(esquema))
        {
            error = "El esquema no puede estar vacío.";
            return false;
        }

        var inicioValido = esquema[0] == '_' || char.IsLetter(esquema[0]);

        var restoValido = true;

        for (var i = 1; i < esquema.Length && restoValido; i++)
            restoValido = esquema[i] == '_' || char.IsLetterOrDigit(esquema[i]);

        if (inicioValido && restoValido)
            return true;

        error =
            $"El esquema '{esquema}' no es válido: debe empezar por letra o guion bajo " +
            "y solo puede contener letras, dígitos o guiones bajos.";
        return false;
    }

    private static bool TryInterpretarProveedor(string valor, out MotorBaseDatosLineaComando motor)
    {
        if (string.Equals(valor, "postgresql", StringComparison.OrdinalIgnoreCase))
        {
            motor = MotorBaseDatosLineaComando.PostgreSql;
            return true;
        }

        if (string.Equals(valor, "sqlserver", StringComparison.OrdinalIgnoreCase))
        {
            motor = MotorBaseDatosLineaComando.SqlServer;
            return true;
        }

        motor = default;
        return false;
    }

    private static bool TryTomarValor(
        IReadOnlyList<string> args,
        ref int indice,
        string opcion,
        out string? valor,
        out string error)
    {
        valor = null;
        error = string.Empty;

        if (indice + 1 >= args.Count)
        {
            error = $"La opción {opcion} requiere un valor.";
            return false;
        }

        valor = args[indice + 1];

        if (string.IsNullOrWhiteSpace(valor))
        {
            valor = null;
            error = $"La opción {opcion} requiere un valor no vacío.";
            return false;
        }

        indice++;
        return true;
    }
}
