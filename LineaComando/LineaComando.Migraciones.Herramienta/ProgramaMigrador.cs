using System.Data.Common;
using System.Globalization;
using PER.Comandos.LineaComandos.Migraciones;

namespace PER.Comandos.LineaComandos.Migraciones.Herramienta;

public static class ProgramaMigrador
{
    public const int CodigoCorrecto = 0;

    public const int CodigoMigracionFallida = 1;

    public const int CodigoArgumentosInvalidos = 2;

    public const int CodigoHayPendientes = 3;

    private static readonly string[] ClavesSensibles = ["Password", "Pwd"];

    public static async Task<int> EjecutarAsync(
        string[] args,
        TextWriter salida,
        TextWriter error,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(salida);
        ArgumentNullException.ThrowIfNull(error);

        var analisis = AnalizadorArgumentos.Analizar(args);

        switch (analisis.Tipo)
        {
            case TipoAnalisisArgumentos.Ayuda:
                await salida.WriteAsync(AyudaMigrador.Texto);
                return CodigoCorrecto;

            case TipoAnalisisArgumentos.Error:
                await error.WriteLineAsync($"Error: {analisis.MensajeError}");
                await error.WriteLineAsync(
                    $"Ejecute 'lineacomando-migrador {AnalizadorArgumentos.OpcionAyuda}' para ver el uso.");
                return CodigoArgumentosInvalidos;
        }

        var opciones = analisis.Opciones!;
        var nombreMotor = NombreMotor(opciones.Motor);
        var migrador = new MigradorLineaComando(
            opciones.Motor,
            opciones.CadenaConexion,
            opciones.Esquema);

        return opciones.Verificar
            ? await VerificarAsync(migrador, opciones, nombreMotor, salida, error, ct)
            : await MigrarAsync(migrador, opciones, nombreMotor, salida, error, ct);
    }

    private static async Task<int> MigrarAsync(
        MigradorLineaComando migrador,
        OpcionesMigrador opciones,
        string nombreMotor,
        TextWriter salida,
        TextWriter error,
        CancellationToken ct)
    {
        var esquema = opciones.Esquema;

        try
        {
            await salida.WriteLineAsync(
                $"Migrando LineaComando con el motor {nombreMotor} en el esquema '{esquema}'...");

            var resultado = await migrador.MigrarAsync(ct);

            if (!resultado.Exitoso)
            {
                var script = resultado.ScriptFallido ?? "(desconocido)";
                var detalle = DescribirError(resultado.Error, opciones.CadenaConexion);

                await error.WriteLineAsync(
                    $"La migración falló en el script '{script}': {detalle}");

                return CodigoMigracionFallida;
            }

            if (resultado.ScriptsEjecutados.Count == 0)
            {
                await salida.WriteLineAsync("Sin scripts pendientes.");
                return CodigoCorrecto;
            }

            await salida.WriteLineAsync(
                $"Scripts aplicados ({resultado.ScriptsEjecutados.Count}):");

            foreach (var script in resultado.ScriptsEjecutados)
                await salida.WriteLineAsync(script);

            return CodigoCorrecto;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await error.WriteLineAsync(
                $"La migración falló: {DescribirError(ex, opciones.CadenaConexion)}");
            return CodigoMigracionFallida;
        }
    }

    private static async Task<int> VerificarAsync(
        MigradorLineaComando migrador,
        OpcionesMigrador opciones,
        string nombreMotor,
        TextWriter salida,
        TextWriter error,
        CancellationToken ct)
    {
        var esquema = opciones.Esquema;

        try
        {
            var pendientes = await migrador.ObtenerPendientesAsync(ct);

            if (pendientes.Count == 0)
            {
                await salida.WriteLineAsync(
                    $"No hay migraciones pendientes en el esquema '{esquema}' ({nombreMotor}).");
                return CodigoCorrecto;
            }

            await salida.WriteLineAsync(
                $"Migraciones pendientes en el esquema '{esquema}' ({nombreMotor}): {pendientes.Count}");

            foreach (var script in pendientes)
                await salida.WriteLineAsync(script);

            return CodigoHayPendientes;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await error.WriteLineAsync(
                $"No se pudieron verificar las migraciones: {DescribirError(ex, opciones.CadenaConexion)}");
            return CodigoMigracionFallida;
        }
    }

    private static string NombreMotor(MotorBaseDatosLineaComando motor)
    {
        return motor == MotorBaseDatosLineaComando.PostgreSql ? "postgresql" : "sqlserver";
    }

    private static string DescribirError(Exception? ex, string cadenaConexion)
    {
        if (ex is null)
            return "error desconocido";

        var mensaje = Sanitizar($"{ex.GetType().Name}: {ex.Message}", cadenaConexion);

        if (ex.InnerException is { } interna)
        {
            var detalleInterno = Sanitizar(interna.Message, cadenaConexion);

            if (!mensaje.Contains(detalleInterno, StringComparison.Ordinal))
                mensaje = $"{mensaje} ({detalleInterno})";
        }

        return mensaje;
    }

    internal static string Sanitizar(string? mensaje, string cadenaConexion)
    {
        if (string.IsNullOrEmpty(mensaje))
            return "error desconocido";

        if (string.IsNullOrWhiteSpace(cadenaConexion))
            return mensaje;

        var resultado = mensaje.Replace(cadenaConexion, "***", StringComparison.OrdinalIgnoreCase);

        foreach (var clave in ClavesSensibles)
        {
            var valor = ObtenerValorClave(cadenaConexion, clave);

            // Valores muy cortos destrozarían el mensaje; la cadena completa ya se sustituyó arriba.
            if (valor is { Length: >= 4 })
                resultado = resultado.Replace(valor, "***", StringComparison.Ordinal);
        }

        return resultado;
    }

    private static string? ObtenerValorClave(string cadenaConexion, string clave)
    {
        try
        {
            var constructor = new DbConnectionStringBuilder { ConnectionString = cadenaConexion };

            if (constructor.TryGetValue(clave, out var valor) && valor is not null)
                return Convert.ToString(valor, CultureInfo.InvariantCulture);
        }
        catch (ArgumentException)
        {
            // Cadena no reconocida por DbConnectionStringBuilder: se intenta a mano.
        }

        foreach (var par in cadenaConexion.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var separador = par.IndexOf('=');

            if (separador <= 0)
                continue;

            var nombre = par[..separador].Trim();

            if (string.Equals(nombre, clave, StringComparison.OrdinalIgnoreCase))
                return par[(separador + 1)..].Trim();
        }

        return null;
    }
}
