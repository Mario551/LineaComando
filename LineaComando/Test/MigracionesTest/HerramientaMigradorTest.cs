using PER.Comandos.LineaComandos.Migraciones;
using PER.Comandos.LineaComandos.Migraciones.Herramienta;

namespace MigracionesTest;

public class HerramientaMigradorTest
{
    private const string ConexionValida = "Host=localhost;Database=per;Username=per;Password=secreta";

    [Theory]
    [InlineData("postgresql", false)]
    [InlineData("PostgreSQL", false)]
    [InlineData("POSTGRESQL", true)]
    [InlineData("sqlserver", false)]
    [InlineData("SqlServer", true)]
    public void Argumentos_Validos_DebenInterpretarse(string proveedor, bool verificar)
    {
        var motoresperado = string.Equals(proveedor, "sqlserver", StringComparison.OrdinalIgnoreCase)
            ? MotorBaseDatosLineaComando.SqlServer
            : MotorBaseDatosLineaComando.PostgreSql;

        var args = ConstruirArgs(proveedor, ConexionValida, "test_lc_mig_herramienta", verificar);

        var analisis = AnalizadorArgumentos.Analizar(args);

        Assert.Equal(TipoAnalisisArgumentos.Ejecutar, analisis.Tipo);
        Assert.Null(analisis.MensajeError);

        var opciones = Assert.IsType<OpcionesMigrador>(analisis.Opciones);
        Assert.Equal(motoresperado, opciones.Motor);
        Assert.Equal(ConexionValida, opciones.CadenaConexion);
        Assert.Equal("test_lc_mig_herramienta", opciones.Esquema);
        Assert.Equal(verificar, opciones.Verificar);
    }

    [Fact]
    public void Conexion_DesdeVariableDeEntorno_DebeUsarseSinArgumento()
    {
        var analisis = AnalizadorArgumentos.Analizar(
            ["--proveedor", "postgresql", "--esquema", "test_lc_mig_herramienta"],
            variable => variable == AnalizadorArgumentos.VariableConexion ? ConexionValida : null);

        Assert.Equal(TipoAnalisisArgumentos.Ejecutar, analisis.Tipo);
        var opciones = Assert.IsType<OpcionesMigrador>(analisis.Opciones);
        Assert.Equal(ConexionValida, opciones.CadenaConexion);
    }

    [Fact]
    public void Conexion_ArgumentoDebeTenerPrioridadSobreLaVariable()
    {
        var analisis = AnalizadorArgumentos.Analizar(
            ["--proveedor", "postgresql", "--conexion", ConexionValida, "--esquema", "test_lc_mig_herramienta"],
            _ => "Host=otro");

        var opciones = Assert.IsType<OpcionesMigrador>(analisis.Opciones);
        Assert.Equal(ConexionValida, opciones.CadenaConexion);
    }

    public static TheoryData<string[]> ArgumentosInvalidos => new()
    {
        // Falta --conexion.
        new[] { "--proveedor", "postgresql", "--esquema", "test_lc_mig_herramienta" },
        // Proveedor desconocido.
        new[] { "--proveedor", "mysql", "--conexion", ConexionValida, "--esquema", "test_lc_mig_herramienta" },
        // Esquema inválido.
        new[] { "--proveedor", "postgresql", "--conexion", ConexionValida, "--esquema", "a-b" },
        // Opción desconocida.
        new[] { "--proveedor", "postgresql", "--conexion", ConexionValida, "--esquema", "test_lc_mig_herramienta", "--xyz", "valor" },
        // Opción sin valor.
        new[] { "--proveedor", "postgresql", "--conexion", ConexionValida, "--esquema" }
    };

    [Theory]
    [MemberData(nameof(ArgumentosInvalidos))]
    public async Task Argumentos_Invalidos_DebenDevolverCodigo2(string[] args)
    {
        var salida = new StringWriter();
        var error = new StringWriter();

        var codigo = await ProgramaMigrador.EjecutarAsync(args, salida, error);

        Assert.Equal(2, codigo);
        Assert.False(string.IsNullOrWhiteSpace(error.ToString()));
        Assert.Contains("--help", error.ToString());
        Assert.Equal(string.Empty, salida.ToString());
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task Ayuda_DebeMostrarUsoYDevolver0(string opcion)
    {
        var salida = new StringWriter();
        var error = new StringWriter();

        var codigo = await ProgramaMigrador.EjecutarAsync([opcion], salida, error);

        Assert.Equal(0, codigo);
        Assert.Equal(string.Empty, error.ToString());

        var texto = salida.ToString();

        Assert.Contains("Uso:", texto);
        Assert.Contains("lineacomando-migrador", texto);
        Assert.Contains("--proveedor", texto);
        Assert.Contains("--conexion", texto);
        Assert.Contains("--esquema", texto);
        Assert.Contains("--verificar", texto);
        Assert.Contains("--help", texto);
        Assert.Contains("Códigos de salida", texto);
        Assert.Contains("Ejemplos", texto);

        foreach (var codigoSalida in new[] { "0", "1", "2", "3" })
            Assert.Contains(codigoSalida, texto);
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task Migrar_EsquemaNuevo_DebeDevolver0YListarScripts(MotorBaseDatosLineaComando motor)
    {
        await using var entorno = await EntornoPrueba.CrearAsync(motor);

        var salida = new StringWriter();
        var error = new StringWriter();

        var codigo = await ProgramaMigrador.EjecutarAsync(
            ConstruirArgs(motor, entorno),
            salida,
            error);

        Assert.Equal(0, codigo);
        Assert.Equal(string.Empty, error.ToString());

        var texto = salida.ToString();

        Assert.Contains("0001", texto);
        Assert.Contains("0002", texto);
        Assert.Contains("0003", texto);
        Assert.True(await entorno.ExisteTablaAsync(MigradorLineaComando.TablaHistorial));
        Assert.Equal(3, (await entorno.LeerHistorialAsync()).Count);
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task Verificar_ConPendientes_DebeDevolver3SinMigrar(MotorBaseDatosLineaComando motor)
    {
        await using var entorno = await EntornoPrueba.CrearAsync(motor);

        var salida = new StringWriter();
        var error = new StringWriter();

        var codigo = await ProgramaMigrador.EjecutarAsync(
            ConstruirArgs(motor, entorno, verificar: true),
            salida,
            error);

        Assert.Equal(3, codigo);
        Assert.Equal(string.Empty, error.ToString());

        var texto = salida.ToString();

        Assert.Contains("0001", texto);
        Assert.Contains("0002", texto);
        Assert.Contains("0003", texto);
        Assert.False(await entorno.ExisteEsquemaAsync());
        Assert.False(await entorno.ExisteTablaAsync(MigradorLineaComando.TablaHistorial));
    }

    [Theory]
    [InlineData(MotorBaseDatosLineaComando.PostgreSql)]
    [InlineData(MotorBaseDatosLineaComando.SqlServer)]
    public async Task Verificar_AlDia_DebeDevolver0(MotorBaseDatosLineaComando motor)
    {
        await using var entorno = await EntornoPrueba.CrearAsync(motor);

        var salidaMigracion = new StringWriter();
        var errorMigracion = new StringWriter();

        var codigoMigracion = await ProgramaMigrador.EjecutarAsync(
            ConstruirArgs(motor, entorno),
            salidaMigracion,
            errorMigracion);

        Assert.Equal(0, codigoMigracion);

        var salida = new StringWriter();
        var error = new StringWriter();

        var codigo = await ProgramaMigrador.EjecutarAsync(
            ConstruirArgs(motor, entorno, verificar: true),
            salida,
            error);

        Assert.Equal(0, codigo);
        Assert.Equal(string.Empty, error.ToString());

        var texto = salida.ToString();

        Assert.DoesNotContain("0001", texto);
        Assert.DoesNotContain("0002", texto);
        Assert.DoesNotContain("0003", texto);
    }

    [Fact]
    public async Task Salida_NoDebeContenerCadenaConexion()
    {
        await using var entorno = await EntornoPrueba.CrearAsync(MotorBaseDatosLineaComando.PostgreSql);

        var salida = new StringWriter();
        var error = new StringWriter();

        var codigo = await ProgramaMigrador.EjecutarAsync(
            ConstruirArgs(entorno.Motor, entorno),
            salida,
            error);

        Assert.Equal(0, codigo);
        ComprobarSinCadena(entorno.CadenaConexion, salida.ToString(), error.ToString());

        const string Clave = "ClaveSecretaMigrador123";

        var cadenaMala =
            $"Host=127.0.0.1;Port=1;Database=no_existe;Username=usuario;Password={Clave};Timeout=2;Pooling=false";

        var salidaMala = new StringWriter();
        var errorMalo = new StringWriter();

        var codigoMalo = await ProgramaMigrador.EjecutarAsync(
            ["--proveedor", "postgresql", "--conexion", cadenaMala, "--esquema", "test_lc_mig_herramienta"],
            salidaMala,
            errorMalo);

        Assert.Equal(1, codigoMalo);
        Assert.False(string.IsNullOrWhiteSpace(errorMalo.ToString()));

        ComprobarSinCadena(cadenaMala, salidaMala.ToString(), errorMalo.ToString());
    }

    private static void ComprobarSinCadena(string cadenaConexion, params string[] textos)
    {
        var clave = ObtenerClave(cadenaConexion);

        foreach (var texto in textos)
        {
            Assert.DoesNotContain(cadenaConexion, texto, StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(clave))
                Assert.DoesNotContain(clave, texto, StringComparison.Ordinal);
        }
    }

    private static string? ObtenerClave(string cadenaConexion)
    {
        foreach (var par in cadenaConexion.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var separador = par.IndexOf('=');

            if (separador <= 0)
                continue;

            if (string.Equals(par[..separador].Trim(), "Password", StringComparison.OrdinalIgnoreCase))
                return par[(separador + 1)..].Trim();
        }

        return null;
    }

    private static string[] ConstruirArgs(
        MotorBaseDatosLineaComando motor,
        EntornoPrueba entorno,
        bool verificar = false)
    {
        var proveedor = motor == MotorBaseDatosLineaComando.PostgreSql ? "postgresql" : "sqlserver";

        return ConstruirArgs(proveedor, entorno.CadenaConexion, entorno.Esquema, verificar);
    }

    private static string[] ConstruirArgs(
        string proveedor,
        string conexion,
        string esquema,
        bool verificar)
    {
        var args = new List<string>
        {
            "--proveedor", proveedor,
            "--conexion", conexion,
            "--esquema", esquema
        };

        if (verificar)
            args.Add("--verificar");

        return args.ToArray();
    }
}
