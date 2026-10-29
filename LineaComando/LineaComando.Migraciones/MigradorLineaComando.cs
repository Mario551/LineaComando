using System.Reflection;
using DbUp;
using DbUp.Builder;
using DbUp.Engine.Output;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace PER.Comandos.LineaComandos.Migraciones;

/// <summary>
/// Aplica los scripts de migración versionados de LineaComando (cola de comandos y
/// event-driven) con DbUp, dejando constancia en la tabla de historial.
/// </summary>
public sealed class MigradorLineaComando
{
    public const string TablaHistorial = "per_migraciones_lineacomando";

    private const string PrefijoPostgreSql = "PER.Comandos.LineaComandos.Migraciones.Scripts.PostgreSql.";
    private const string PrefijoSqlServer = "PER.Comandos.LineaComandos.Migraciones.Scripts.SqlServer.";

    private readonly MotorBaseDatosLineaComando _motor;
    private readonly string _cadenaConexion;
    private readonly string _esquema;
    private readonly ILogger? _logger;

    public MigradorLineaComando(
        MotorBaseDatosLineaComando motor,
        string cadenaConexion,
        string esquema,
        ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(cadenaConexion))
            throw new ArgumentException("La cadena de conexión no puede estar vacía.", nameof(cadenaConexion));

        _motor = motor;
        _cadenaConexion = cadenaConexion;
        _esquema = ValidarEsquema(esquema);
        _logger = logger;
    }

    /// <summary>Esquema sobre el que se aplican las migraciones.</summary>
    public string Esquema => _esquema;

    /// <summary>Motor de base de datos configurado.</summary>
    public MotorBaseDatosLineaComando Motor => _motor;

    /// <summary>
    /// Aplica los scripts pendientes. Crea el esquema si no existe y configura DbUp con
    /// el historial en <see cref="TablaHistorial"/> y una transacción por script.
    /// </summary>
    public async Task<ResultadoMigracionLineaComando> MigrarAsync(CancellationToken ct = default)
    {
        var pendientes = await ObtenerPendientesAsync(ct);

        await CrearEsquemaSiNoExisteAsync(ct);

        var constructor = CrearConstructor();

        DbUp.Engine.DatabaseUpgradeResult resultado;
        try
        {
            resultado = constructor.Build().PerformUpgrade();
        }
        catch (Exception ex)
        {
            return new ResultadoMigracionLineaComando(
                exitoso: false,
                scriptsEjecutados: Array.Empty<string>(),
                scriptFallido: pendientes.FirstOrDefault(),
                error: ex);
        }

        var ejecutados = resultado.Scripts.Select(s => s.Name).ToArray();

        if (resultado.Successful)
        {
            _logger?.LogInformation(
                "Migraciones de LineaComando aplicadas en el esquema {Esquema} ({Motor}): {Cantidad} script(s).",
                _esquema,
                _motor,
                ejecutados.Length);

            return new ResultadoMigracionLineaComando(true, ejecutados);
        }

        var scriptFallido = DeterminarScriptFallido(pendientes, ejecutados, resultado.Error);

        _logger?.LogError(
            resultado.Error,
            "Falló la migración de LineaComando en el esquema {Esquema} ({Motor}), script {Script}.",
            _esquema,
            _motor,
            scriptFallido);

        return new ResultadoMigracionLineaComando(false, ejecutados, scriptFallido, resultado.Error);
    }

    /// <summary>
    /// Devuelve los nombres de los scripts que aún no se han aplicado. No ejecuta nada
    /// y no crea el esquema: si el esquema o el historial no existen, todos están pendientes.
    /// </summary>
    public async Task<IReadOnlyList<string>> ObtenerPendientesAsync(CancellationToken ct = default)
    {
        var scripts = ObtenerNombresScripts();
        var aplicados = await LeerScriptsAplicadosAsync(ct);

        if (aplicados.Count == 0)
            return scripts;

        return scripts.Where(script => !EstaAplicado(script, aplicados)).ToArray();
    }

    private IReadOnlyList<string> ObtenerNombresScripts()
    {
        var prefijo = _motor == MotorBaseDatosLineaComando.PostgreSql
            ? PrefijoPostgreSql
            : PrefijoSqlServer;

        var nombres = typeof(MigradorLineaComando).Assembly
            .GetManifestResourceNames()
            .Where(nombre => nombre.StartsWith(prefijo, StringComparison.Ordinal))
            .OrderBy(nombre => nombre, StringComparer.Ordinal)
            .ToArray();

        return nombres;
    }

    private UpgradeEngineBuilder CrearConstructor()
    {
        var prefijo = _motor == MotorBaseDatosLineaComando.PostgreSql
            ? PrefijoPostgreSql
            : PrefijoSqlServer;

        var constructor = _motor == MotorBaseDatosLineaComando.PostgreSql
            ? DeployChanges.To.PostgresqlDatabase(_cadenaConexion)
            : DeployChanges.To.SqlDatabase(_cadenaConexion);

        constructor = constructor
            .WithScriptsEmbeddedInAssembly(
                typeof(MigradorLineaComando).Assembly,
                nombre => nombre.StartsWith(prefijo, StringComparison.Ordinal))
            .WithVariable("esquema", _esquema)
            .WithTransactionPerScript();

        constructor = _motor == MotorBaseDatosLineaComando.PostgreSql
            ? constructor.JournalToPostgresqlTable(_esquema, TablaHistorial)
            : constructor.JournalToSqlTable(_esquema, TablaHistorial);

        return constructor.LogTo(_logger is null
            ? new RegistroNulo()
            : new RegistroDbUp(_logger));
    }

    private async Task CrearEsquemaSiNoExisteAsync(CancellationToken ct)
    {
        if (_motor == MotorBaseDatosLineaComando.PostgreSql)
        {
            await using var conexion = new NpgsqlConnection(_cadenaConexion);
            await conexion.OpenAsync(ct);
            await using var comando = new NpgsqlCommand($"CREATE SCHEMA IF NOT EXISTS \"{_esquema}\";", conexion);
            await comando.ExecuteNonQueryAsync(ct);
            return;
        }

        await using var conexionSql = new SqlConnection(_cadenaConexion);
        await conexionSql.OpenAsync(ct);
        await using var comandoSql = new SqlCommand(
            $"IF SCHEMA_ID(N'{_esquema}') IS NULL EXEC(N'CREATE SCHEMA [{_esquema}]');",
            conexionSql);
        await comandoSql.ExecuteNonQueryAsync(ct);
    }

    private async Task<IReadOnlyList<string>> LeerScriptsAplicadosAsync(CancellationToken ct)
    {
        if (!await ExisteTablaHistorialAsync(ct))
            return Array.Empty<string>();

        var nombres = new List<string>();

        if (_motor == MotorBaseDatosLineaComando.PostgreSql)
        {
            await using var conexion = new NpgsqlConnection(_cadenaConexion);
            await conexion.OpenAsync(ct);
            await using var comando = new NpgsqlCommand(
                $"SELECT scriptname FROM \"{_esquema}\".\"{TablaHistorial}\";",
                conexion);
            await using var lector = await comando.ExecuteReaderAsync(ct);
            while (await lector.ReadAsync(ct))
                nombres.Add(lector.GetString(0));

            return nombres;
        }

        await using var conexionSql = new SqlConnection(_cadenaConexion);
        await conexionSql.OpenAsync(ct);
        await using var comandoSql = new SqlCommand(
            $"SELECT ScriptName FROM [{_esquema}].[{TablaHistorial}];",
            conexionSql);
        await using var lectorSql = await comandoSql.ExecuteReaderAsync(ct);
        while (await lectorSql.ReadAsync(ct))
            nombres.Add(lectorSql.GetString(0));

        return nombres;
    }

    private async Task<bool> ExisteTablaHistorialAsync(CancellationToken ct)
    {
        if (_motor == MotorBaseDatosLineaComando.PostgreSql)
        {
            await using var conexion = new NpgsqlConnection(_cadenaConexion);
            await conexion.OpenAsync(ct);
            await using var comando = new NpgsqlCommand(
                """
                SELECT EXISTS (
                    SELECT 1
                    FROM information_schema.tables
                    WHERE table_schema = @esquema
                      AND table_name = @tabla
                );
                """,
                conexion);
            comando.Parameters.AddWithValue("esquema", _esquema);
            comando.Parameters.AddWithValue("tabla", TablaHistorial);

            var existe = await comando.ExecuteScalarAsync(ct);
            return existe is true;
        }

        await using var conexionSql = new SqlConnection(_cadenaConexion);
        await conexionSql.OpenAsync(ct);
        await using var comandoSql = new SqlCommand(
            """
            SELECT CASE
                WHEN OBJECT_ID(QUOTENAME(@esquema) + N'.' + QUOTENAME(@tabla), N'U') IS NULL THEN 0
                ELSE 1
            END;
            """,
            conexionSql);
        comandoSql.Parameters.AddWithValue("esquema", _esquema);
        comandoSql.Parameters.AddWithValue("tabla", TablaHistorial);

        var existeSql = await comandoSql.ExecuteScalarAsync(ct);
        return existeSql is not null and not DBNull && Convert.ToInt32(existeSql) == 1;
    }

    private static bool EstaAplicado(string script, IReadOnlyList<string> aplicados)
    {
        foreach (var aplicado in aplicados)
        {
            if (string.Equals(aplicado, script, StringComparison.OrdinalIgnoreCase))
                return true;

            // DbUp puede registrar el nombre sin el espacio de nombres del proyecto.
            if (script.EndsWith("." + aplicado, StringComparison.OrdinalIgnoreCase))
                return true;

            if (aplicado.EndsWith("." + script, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string? DeterminarScriptFallido(
        IReadOnlyList<string> pendientes,
        IReadOnlyList<string> ejecutados,
        Exception? error)
    {
        var mensaje = error?.ToString();

        if (!string.IsNullOrEmpty(mensaje))
        {
            var mencionado = pendientes.FirstOrDefault(
                pendiente => mensaje.Contains(pendiente, StringComparison.OrdinalIgnoreCase));

            if (mencionado is not null)
                return mencionado;
        }

        return ejecutados.Count < pendientes.Count
            ? pendientes[ejecutados.Count]
            : pendientes.LastOrDefault();
    }

    private static string ValidarEsquema(string esquema)
    {
        if (string.IsNullOrWhiteSpace(esquema))
            throw new ArgumentException("El esquema no puede estar vacío.", nameof(esquema));

        if (!EsInicioIdentificadorValido(esquema[0]))
            throw new ArgumentException($"El esquema '{esquema}' no es válido.", nameof(esquema));

        for (int i = 1; i < esquema.Length; i++)
        {
            if (!EsParteIdentificadorValida(esquema[i]))
                throw new ArgumentException($"El esquema '{esquema}' no es válido.", nameof(esquema));
        }

        return esquema;
    }

    private static bool EsInicioIdentificadorValido(char caracter)
    {
        return caracter == '_' || char.IsLetter(caracter);
    }

    private static bool EsParteIdentificadorValida(char caracter)
    {
        return caracter == '_' || char.IsLetterOrDigit(caracter);
    }

    private sealed class RegistroNulo : IUpgradeLog
    {
        public void LogTrace(string format, params object[] args)
        {
        }

        public void LogDebug(string format, params object[] args)
        {
        }

        public void LogInformation(string format, params object[] args)
        {
        }

        public void LogWarning(string format, params object[] args)
        {
        }

        public void LogError(string format, params object[] args)
        {
        }

        public void LogError(Exception ex, string format, params object[] args)
        {
        }
    }

    private sealed class RegistroDbUp : IUpgradeLog
    {
        private readonly ILogger _logger;

        public RegistroDbUp(ILogger logger)
        {
            _logger = logger;
        }

        public void LogTrace(string format, params object[] args) => _logger.LogTrace(format, args);

        public void LogDebug(string format, params object[] args) => _logger.LogDebug(format, args);

        public void LogInformation(string format, params object[] args) => _logger.LogInformation(format, args);

        public void LogWarning(string format, params object[] args) => _logger.LogWarning(format, args);

        public void LogError(string format, params object[] args) => _logger.LogError(format, args);

        public void LogError(Exception ex, string format, params object[] args) => _logger.LogError(ex, format, args);
    }
}
