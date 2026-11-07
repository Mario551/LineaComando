using MigracionesTest.V0;
using PER.Comandos.LineaComandos.Migraciones;

namespace MigracionesTest;

public class MigradorLineaComandoTest
{
    private static readonly string[] TablasCola =
    [
        "per_comandos_registrados",
        "per_cola_comandos_estados",
        "per_cola_comandos",
        "per_cola_comandos_resultados"
    ];

    private static readonly string[] TablasEventDriven =
    [
        "per_tipos_evento",
        "per_manejadores_evento",
        "per_disparadores_manejador",
        "per_eventos_outbox"
    ];

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task MigrarLineaComando_BaseVacia_DebeCrearTablasYRegistrarScripts(
        MotorBaseDatosLineaComando motor)
    {
        await using var entorno = await EntornoPrueba.CrearAsync(motor);

        var resultado = await entorno.CrearMigrador().MigrarAsync();

        Assert.True(resultado.Exitoso, resultado.Error?.ToString());
        Assert.Equal(3, resultado.ScriptsEjecutados.Count);

        foreach (var tabla in TablasCola.Concat(TablasEventDriven))
        {
            Assert.True(
                await entorno.ExisteTablaAsync(tabla),
                $"Falta la tabla {tabla} en el esquema {entorno.Esquema}");
        }

        var historial = await entorno.LeerHistorialAsync();

        Assert.Contains(historial, nombre => nombre.EndsWith("0001_cola.sql", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(historial, nombre => nombre.EndsWith("0002_event_driven.sql", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(historial, nombre => nombre.EndsWith("0003_latido_procesamiento_comando.sql", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task MigrarLineaComando_BaseV0ConDatos_DebeRegistrarSinPerderDatos(
        MotorBaseDatosLineaComando motor)
    {
        await using var entorno = await EntornoPrueba.CrearAsync(motor);

        await CreadorBaseV0.CrearAsync(entorno);
        var idComando = await InsertarComandoAsync(entorno);

        var resultado = await entorno.CrearMigrador().MigrarAsync();

        Assert.True(resultado.Exitoso, resultado.Error?.ToString());
        Assert.Equal(3, resultado.ScriptsEjecutados.Count);

        var historial = await entorno.LeerHistorialAsync();
        Assert.Equal(3, historial.Count);
        Assert.Contains(historial, nombre => nombre.EndsWith("0001_cola.sql", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(historial, nombre => nombre.EndsWith("0002_event_driven.sql", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(historial, nombre => nombre.EndsWith("0003_latido_procesamiento_comando.sql", StringComparison.OrdinalIgnoreCase));

        var comandos = await entorno.ConsultarAsync($@"
SELECT ruta_comando, estado, argumentos
FROM {TablaCalificada(entorno, "per_cola_comandos")}
WHERE id = {idComando};");

        var comando = Assert.Single(comandos);
        Assert.Equal("comando.migracion.prueba", comando[0]);
        Assert.Equal("pendiente", comando[1]);
        Assert.Equal("--valor 1", comando[2]);

        var registrados = await entorno.EscalarAsync(
            $"SELECT count(*) FROM {TablaCalificada(entorno, "per_comandos_registrados")};");

        Assert.Equal(1, Convert.ToInt32(registrados));
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task MigrarLineaComando_BaseCon0001Y0002_DebeAgregarLatido(
        MotorBaseDatosLineaComando motor)
    {
        // La base v0 representa el esquema ya creado por 0001 y 0002, con datos.
        await using var entorno = await EntornoPrueba.CrearAsync(motor);

        await CreadorBaseV0.CrearAsync(entorno);
        var idComando = await InsertarComandoAsync(entorno);

        var resultado = await entorno.CrearMigrador().MigrarAsync();

        Assert.True(resultado.Exitoso, resultado.Error?.ToString());
        Assert.Contains(
            resultado.ScriptsEjecutados,
            nombre => nombre.EndsWith("0003_latido_procesamiento_comando.sql", StringComparison.OrdinalIgnoreCase));

        var sqlColumna = motor == MotorBaseDatosLineaComando.PostgreSql
            ? $"SELECT count(*) FROM information_schema.columns WHERE table_schema = '{entorno.Esquema}' " +
              "AND table_name = 'per_cola_comandos' AND column_name = 'latido_procesamiento_comando';"
            : $"SELECT count(*) FROM sys.columns c " +
              "JOIN sys.tables t ON t.object_id = c.object_id " +
              "JOIN sys.schemas s ON s.schema_id = t.schema_id " +
              $"WHERE s.name = N'{entorno.Esquema}' AND t.name = N'per_cola_comandos' " +
              "AND c.name = N'latido_procesamiento_comando';";

        Assert.Equal(1, Convert.ToInt32(await entorno.EscalarAsync(sqlColumna)));

        var estado = await entorno.EscalarAsync(
            $"SELECT estado FROM {TablaCalificada(entorno, "per_cola_comandos")} WHERE id = {idComando};");

        Assert.Equal("pendiente", estado);
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task MigrarLineaComando_SegundaEjecucion_NoDebeEjecutarScripts(
        MotorBaseDatosLineaComando motor)
    {
        await using var entorno = await EntornoPrueba.CrearAsync(motor);
        var migrador = entorno.CrearMigrador();

        var primera = await migrador.MigrarAsync();
        Assert.True(primera.Exitoso, primera.Error?.ToString());
        Assert.Equal(3, primera.ScriptsEjecutados.Count);

        var segunda = await migrador.MigrarAsync();

        Assert.True(segunda.Exitoso, segunda.Error?.ToString());
        Assert.Empty(segunda.ScriptsEjecutados);
        Assert.Empty(await migrador.ObtenerPendientesAsync());
    }

    [Fact]
    public async Task MigrarLineaComando_FuncionConDolares_DebeSustituirSoloEsquema()
    {
        await using var entorno = await EntornoPrueba.CrearAsync(MotorBaseDatosLineaComando.PostgreSql);

        var resultado = await entorno.CrearMigrador().MigrarAsync();
        Assert.True(resultado.Exitoso, resultado.Error?.ToString());

        var pendientes = await entorno.ConsultarTextoAsync(
            $"SELECT count(*) FROM \"{entorno.Esquema}\".obtener_comandos_pendientes();");

        Assert.Equal("0", Assert.Single(pendientes));

        var definiciones = await entorno.ConsultarTextoAsync($@"
SELECT pg_get_functiondef(p.oid)
FROM pg_proc p
JOIN pg_namespace n ON n.oid = p.pronamespace
WHERE n.nspname = '{entorno.Esquema}'
  AND p.proname = 'obtener_comandos_pendientes';");

        var definicion = Assert.Single(definiciones);

        Assert.Contains($"\"{entorno.Esquema}\".per_cola_comandos", definicion);
        Assert.DoesNotContain("$esquema$", definicion);
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task MigrarLineaComando_EsquemaPersonalizado_DebeCrearHistorialEnEseEsquema(
        MotorBaseDatosLineaComando motor)
    {
        await using var entorno = await EntornoPrueba.CrearAsync(motor);

        var objetosPrevios = await ContarObjetosEnEsquemaPredeterminadoAsync(entorno);

        var resultado = await entorno.CrearMigrador().MigrarAsync();
        Assert.True(resultado.Exitoso, resultado.Error?.ToString());

        Assert.NotEqual(
            motor == MotorBaseDatosLineaComando.PostgreSql ? "public" : "dbo",
            entorno.Esquema);

        Assert.True(await entorno.ExisteTablaAsync(MigradorLineaComando.TablaHistorial));

        foreach (var tabla in TablasCola.Concat(TablasEventDriven))
            Assert.True(await entorno.ExisteTablaAsync(tabla), $"Falta la tabla {tabla}");

        Assert.Equal(3, (await entorno.LeerHistorialAsync()).Count);
        Assert.False(await ExisteHistorialEnEsquemaPredeterminadoAsync(entorno));

        var objetosPosteriores = await ContarObjetosEnEsquemaPredeterminadoAsync(entorno);
        Assert.Equal(objetosPrevios, objetosPosteriores);
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task ObtenerPendientes_EsquemaInexistente_DebeDevolverTodos(
        MotorBaseDatosLineaComando motor)
    {
        await using var entorno = await EntornoPrueba.CrearAsync(motor);
        var migrador = entorno.CrearMigrador();

        var pendientes = await migrador.ObtenerPendientesAsync();

        Assert.Equal(3, pendientes.Count);
        Assert.Contains(pendientes, nombre => nombre.EndsWith("0001_cola.sql", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(pendientes, nombre => nombre.EndsWith("0002_event_driven.sql", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(pendientes, nombre => nombre.EndsWith("0003_latido_procesamiento_comando.sql", StringComparison.OrdinalIgnoreCase));
        Assert.False(await entorno.ExisteEsquemaAsync());
        Assert.False(await entorno.ExisteTablaAsync(MigradorLineaComando.TablaHistorial));
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task Scripts_DebenCrearMismosObjetosQueInicializadores(
        MotorBaseDatosLineaComando motor)
    {
        await using var esquemaV0 = await EntornoPrueba.CrearAsync(motor);
        await using var esquemaMigrado = await EntornoPrueba.CrearAsync(motor);

        await CreadorBaseV0.CrearAsync(esquemaV0);

        var resultado = await esquemaMigrado.CrearMigrador().MigrarAsync();
        Assert.True(resultado.Exitoso, resultado.Error?.ToString());

        var objetosV0 = await ComparadorEsquemas.LeerAsync(esquemaV0);
        var objetosMigrado = await ComparadorEsquemas.LeerAsync(esquemaMigrado);

        Assert.True(objetosV0.Count > 20, $"El esquema v0 solo tiene {objetosV0.Count} objetos.");

        // 0003 es una migración aditiva intencional: añade el latido y recrea las
        // rutinas de la cola. Esas diferencias no son una deriva de 0001/0002 y se
        // cubren en las pruebas específicas de la migración 0003.
        objetosV0 = objetosV0.Where(objeto => !EsObjetoDeLatidoProcesamiento(objeto)).ToList();
        objetosMigrado = objetosMigrado.Where(objeto => !EsObjetoDeLatidoProcesamiento(objeto)).ToList();

        var soloEnV0 = objetosV0.Except(objetosMigrado).ToList();
        var soloEnMigrado = objetosMigrado.Except(objetosV0).ToList();

        Assert.True(
            soloEnV0.Count == 0 && soloEnMigrado.Count == 0,
            "Diferencias entre inicializadores y scripts:" +
            Environment.NewLine +
            "  Solo en inicializadores: " + string.Join(" | ", soloEnV0) + Environment.NewLine +
            "  Solo en migraciones: " + string.Join(" | ", soloEnMigrado));
    }

    private static async Task<long> InsertarComandoAsync(EntornoPrueba entorno)
    {
        var registrados = TablaCalificada(entorno, "per_comandos_registrados");
        var cola = TablaCalificada(entorno, "per_cola_comandos");

        await entorno.EjecutarSqlAsync($@"
INSERT INTO {registrados} (ruta_comando, descripcion)
VALUES ('comando.migracion.prueba', 'comando de prueba');

INSERT INTO {cola} (id_comando_registrado, ruta_comando, argumentos, datos_comando)
VALUES (
    (SELECT id FROM {registrados} WHERE ruta_comando = 'comando.migracion.prueba'),
    'comando.migracion.prueba',
    '--valor 1',
    {(entorno.Motor == MotorBaseDatosLineaComando.PostgreSql ? @"'{""origen"":""v0""}'" : @"N'{""origen"":""v0""}'")}
);");

        var id = await entorno.EscalarAsync(
            $"SELECT id FROM {cola} WHERE ruta_comando = 'comando.migracion.prueba';");

        return Convert.ToInt64(id);
    }

    private static string TablaCalificada(EntornoPrueba entorno, string tabla)
    {
        return entorno.Motor == MotorBaseDatosLineaComando.PostgreSql
            ? $"\"{entorno.Esquema}\".{tabla}"
            : $"[{entorno.Esquema}].{tabla}";
    }

    private static bool EsObjetoDeLatidoProcesamiento(string objeto)
    {
        if (objeto.Contains("latido_procesamiento_comando", StringComparison.Ordinal))
            return true;

        string[] rutinas =
        [
            "obtener_comandos_pendientes",
            "marcar_comandos_procesando",
            "renovar_latido_procesamiento",
            "marcar_comandos_abandonados_fallidos",
            "obtener_proximo_vencimiento_procesamiento"
        ];

        return objeto.StartsWith("modulo:", StringComparison.Ordinal)
            && rutinas.Any(nombre =>
                objeto.Contains($"modulo:{nombre}|", StringComparison.Ordinal)
                || objeto.Contains($"|{nombre}|", StringComparison.Ordinal));
    }

    private static async Task<bool> ExisteHistorialEnEsquemaPredeterminadoAsync(EntornoPrueba entorno)
    {
        var tabla = MigradorLineaComando.TablaHistorial;

        var sql = entorno.Motor == MotorBaseDatosLineaComando.PostgreSql
            ? $"SELECT EXISTS (SELECT 1 FROM information_schema.tables " +
              $"WHERE table_schema = 'public' AND table_name = '{tabla}');"
            : $"SELECT CASE WHEN OBJECT_ID(N'[dbo].[{tabla}]', N'U') IS NULL THEN 0 ELSE 1 END;";

        return Convert.ToInt32(await entorno.EscalarAsync(sql)) == 1;
    }

    private static async Task<int> ContarObjetosEnEsquemaPredeterminadoAsync(EntornoPrueba entorno)
    {
        var nombres = TablasCola
            .Concat(TablasEventDriven)
            .Append(MigradorLineaComando.TablaHistorial);

        var lista = string.Join(
            ", ",
            nombres.Select(nombre => $"'{nombre}'"));

        var sql = entorno.Motor == MotorBaseDatosLineaComando.PostgreSql
            ? $"SELECT count(*) FROM information_schema.tables " +
              $"WHERE table_schema = 'public' AND table_name IN ({lista});"
            : $"SELECT count(*) FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id " +
              $"WHERE s.name = N'dbo' AND t.name IN (N'{string.Join("', N'", nombres)}');";

        return Convert.ToInt32(await entorno.EscalarAsync(sql));
    }
}
