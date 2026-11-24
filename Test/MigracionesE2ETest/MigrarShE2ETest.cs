using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PER.Comandos.LineaComandos.Migraciones;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;
using static MigracionesE2ETest.BaseDatosE2E;

namespace MigracionesE2ETest;

/// <summary>
/// Prueba E2E de los migradores distribuidos: ejecuta el migrar.sh real y comprueba
/// los historiales y el arranque del host. Las pruebas son lentas, por eso llevan
/// [Trait("Category", "MigracionesE2E")].
/// </summary>
[Trait("Category", "MigracionesE2E")]
public class MigrarShE2ETest : IClassFixture<MigradoresGenerados>
{
    private readonly MigradoresGenerados migradores;

    public MigrarShE2ETest(MigradoresGenerados migradores)
    {
        this.migradores = migradores;
    }

    public static IEnumerable<object[]> Motores
    {
        get
        {
            yield return [MotorE2E.PostgreSql];
            yield return [MotorE2E.SqlServer];
        }
    }

    public static IEnumerable<object[]> CasosValidacion
    {
        get
        {
            string[] casos =
            [
                "proveedor_desconocido",
                "modulo_desconocido",
                "esquema_repetido",
                "esquema_invalido"
            ];

            foreach (MotorE2E motor in new[] { MotorE2E.PostgreSql, MotorE2E.SqlServer })
            {
                foreach (string caso in casos)
                {
                    yield return [motor, caso];
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(CasosValidacion))]
    public async Task MigrarSh_ValidacionPrevia_DebeFallarSinEjecutar(
        MotorE2E motor,
        string caso)
    {
        SaltarSiNoDisponible(motor);
        migradores.ExigirGeneracion();

        await using EsquemasPruebaE2E esquemas = new(motor);
        using DirectorioTemporalE2E temporal = new();
        string conexion = CadenaConexion(motor);
        string proveedor = Proveedor(motor);
        List<string> argumentos = ["--conexion", conexion];
        List<string> esquemasQueNoDebenExistir = [];

        switch (caso)
        {
            case "proveedor_desconocido":
                string lcProveedor = esquemas.Nuevo("val_prov_lc");
                string msjProveedor = esquemas.Nuevo("val_prov_msj");
                argumentos.InsertRange(0,
                [
                    "--proveedor", "mysql",
                    "--esquema-lineacomando", lcProveedor,
                    "--esquema-mensajeria", msjProveedor,
                    "--modulos-mensajeria", "infobip"
                ]);
                esquemasQueNoDebenExistir.Add(lcProveedor);
                esquemasQueNoDebenExistir.Add(msjProveedor);
                break;

            case "modulo_desconocido":
                string lcModulo = esquemas.Nuevo("val_mod_lc");
                string msjModulo = esquemas.Nuevo("val_mod_msj");
                string destinosModulo = temporal.Escribir(
                    "modulo.conf",
                    $"{lcModulo} {msjModulo} xyz{Environment.NewLine}");
                argumentos.InsertRange(0,
                [
                    "--proveedor", proveedor,
                    "--destinos", destinosModulo
                ]);
                esquemasQueNoDebenExistir.Add(lcModulo);
                esquemasQueNoDebenExistir.Add(msjModulo);
                break;

            case "esquema_repetido":
                string lcRepetido = esquemas.Nuevo("val_rep_lc");
                string msjRepetido1 = esquemas.Nuevo("val_rep_msj1");
                string msjRepetido2 = esquemas.Nuevo("val_rep_msj2");
                string destinosRepetidos = temporal.Escribir(
                    "repetido.conf",
                    $"{lcRepetido} {msjRepetido1} -{Environment.NewLine}"
                    + $"{lcRepetido} {msjRepetido2} -{Environment.NewLine}");
                argumentos.InsertRange(0,
                [
                    "--proveedor", proveedor,
                    "--destinos", destinosRepetidos
                ]);
                esquemasQueNoDebenExistir.Add(lcRepetido);
                esquemasQueNoDebenExistir.Add(msjRepetido1);
                esquemasQueNoDebenExistir.Add(msjRepetido2);
                break;

            case "esquema_invalido":
                string msjInvalido = esquemas.Nuevo("val_inv_msj");
                argumentos.InsertRange(0,
                [
                    "--proveedor", proveedor,
                    "--esquema-lineacomando", "a-b",
                    "--esquema-mensajeria", msjInvalido
                ]);
                esquemasQueNoDebenExistir.Add("a-b");
                esquemasQueNoDebenExistir.Add(msjInvalido);
                break;

            default:
                Assert.Fail($"Caso de validación desconocido: {caso}.");
                break;
        }

        ResultadoProceso resultado = await MigrarSh.EjecutarAsync(
            migradores,
            argumentos,
            temporal.Ruta);

        Assert.True(
            resultado.CodigoSalida == 2,
            $"Se esperaba código 2 y se obtuvo {resultado.CodigoSalida}."
            + Environment.NewLine
            + "STDOUT:"
            + Environment.NewLine
            + resultado.Salida
            + Environment.NewLine
            + "STDERR:"
            + Environment.NewLine
            + resultado.Error);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
        Assert.Contains("ERROR:", resultado.Error);

        foreach (string esquema in esquemasQueNoDebenExistir)
        {
            Assert.False(
                await ExisteEsquemaAsync(motor, esquema),
                $"La validación previa no debía crear el esquema '{esquema}'.");
        }
    }

    [Theory]
    [MemberData(nameof(Motores))]
    public async Task MigrarSh_DosDestinos_BaseVaciaYV0_DebeMigrarYArrancarHost(
        MotorE2E motor)
    {
        SaltarSiNoDisponible(motor);
        migradores.ExigirGeneracion();

        await using EsquemasPruebaE2E esquemas = new(motor);
        using DirectorioTemporalE2E temporal = new();
        string conexion = CadenaConexion(motor);
        string proveedor = Proveedor(motor);
        string esquemaA = esquemas.Nuevo("dos_a");
        string esquemaB = esquemas.Nuevo("dos_b");

        // B se migra primero para poder simular después una base v0.
        string destinosB = temporal.Escribir(
            "destino_b.conf",
            $"{esquemaB} {esquemaB} infobip{Environment.NewLine}");
        ResultadoProceso preparacionB = await MigrarSh.EjecutarAsync(
            migradores,
            ["--proveedor", proveedor, "--conexion", conexion, "--destinos", destinosB],
            temporal.Ruta);

        Assert.True(
            preparacionB.CodigoSalida == 0,
            $"La preparación de B falló con código {preparacionB.CodigoSalida}."
            + Environment.NewLine
            + "STDOUT:"
            + Environment.NewLine
            + preparacionB.Salida
            + Environment.NewLine
            + "STDERR:"
            + Environment.NewLine
            + preparacionB.Error);
        Assert.True(
            await ExisteColumnaAsync(
                motor,
                esquemaB,
                TablaInformacionTecnica,
                "cached_tokens"));

        await ConvertirEnV0Async(motor, esquemaB);

        Assert.False(
            await ExisteTablaAsync(motor, esquemaB, TablaHistorialLineaComando));
        Assert.False(
            await ExisteTablaAsync(motor, esquemaB, TablaHistorialMensajeria));
        Assert.False(
            await ExisteTablaAsync(motor, esquemaB, TablaHistorialInfobip));
        Assert.False(
            await ExisteColumnaAsync(
                motor,
                esquemaB,
                TablaInformacionTecnica,
                "cached_tokens"));

        string destinos = temporal.Escribir(
            "destinos.conf",
            $"{esquemaA} {esquemaA} infobip{Environment.NewLine}"
            + $"{esquemaB} {esquemaB} infobip{Environment.NewLine}");

        ResultadoProceso primeraPasada = await MigrarSh.EjecutarAsync(
            migradores,
            ["--proveedor", proveedor, "--conexion", conexion, "--destinos", destinos],
            temporal.Ruta);

        Assert.True(
            primeraPasada.CodigoSalida == 0,
            $"La primera pasada falló con código {primeraPasada.CodigoSalida}."
            + Environment.NewLine
            + "STDOUT:"
            + Environment.NewLine
            + primeraPasada.Salida
            + Environment.NewLine
            + "STDERR:"
            + Environment.NewLine
            + primeraPasada.Error);

        int scriptsLineaComando = await ContarScriptsLineaComandoAsync(motor);
        int migracionesMensajeria = ContarMigraciones(motor, ComponenteMigracion.Mensajeria);
        int migracionesInfobip = ContarMigraciones(motor, ComponenteMigracion.Infobip);

        List<string> lcA = await LeerHistorialLineaComandoAsync(motor, esquemaA);
        List<string> msjA = await LeerHistorialAsync(
            motor,
            esquemaA,
            TablaHistorialMensajeria);
        List<string> infA = await LeerHistorialAsync(
            motor,
            esquemaA,
            TablaHistorialInfobip);
        Assert.Equal(scriptsLineaComando, lcA.Count);
        Assert.Equal(migracionesMensajeria, msjA.Count);
        Assert.Equal(migracionesInfobip, infA.Count);

        List<string> lcB = await LeerHistorialLineaComandoAsync(motor, esquemaB);
        List<string> msjB = await LeerHistorialAsync(
            motor,
            esquemaB,
            TablaHistorialMensajeria);
        List<string> infB = await LeerHistorialAsync(
            motor,
            esquemaB,
            TablaHistorialInfobip);
        Assert.Equal(scriptsLineaComando, lcB.Count);
        Assert.Equal(migracionesMensajeria, msjB.Count);
        Assert.Contains(msjB, id => id.EndsWith("_0000_Inicial", StringComparison.Ordinal));
        Assert.Contains(msjB, id => id.EndsWith("_0001_CachedTokens", StringComparison.Ordinal));
        Assert.Equal(migracionesInfobip, infB.Count);
        Assert.Contains(infB, id => id.EndsWith("_0000_Inicial", StringComparison.Ordinal));
        Assert.True(
            await ExisteColumnaAsync(
                motor,
                esquemaB,
                TablaInformacionTecnica,
                "cached_tokens"),
            "La migración 0001_CachedTokens debía restaurar la columna en B.");

        ResultadoProceso segundaPasada = await MigrarSh.EjecutarAsync(
            migradores,
            ["--proveedor", proveedor, "--conexion", conexion, "--destinos", destinos],
            temporal.Ruta);

        Assert.True(
            segundaPasada.CodigoSalida == 0,
            $"La segunda pasada falló con código {segundaPasada.CodigoSalida}."
            + Environment.NewLine
            + "STDOUT:"
            + Environment.NewLine
            + segundaPasada.Salida
            + Environment.NewLine
            + "STDERR:"
            + Environment.NewLine
            + segundaPasada.Error);

        Assert.Equal(lcA, await LeerHistorialLineaComandoAsync(motor, esquemaA));
        Assert.Equal(
            msjA,
            await LeerHistorialAsync(motor, esquemaA, TablaHistorialMensajeria));
        Assert.Equal(
            infA,
            await LeerHistorialAsync(motor, esquemaA, TablaHistorialInfobip));
        Assert.Equal(lcB, await LeerHistorialLineaComandoAsync(motor, esquemaB));
        Assert.Equal(
            msjB,
            await LeerHistorialAsync(motor, esquemaB, TablaHistorialMensajeria));
        Assert.Equal(
            infB,
            await LeerHistorialAsync(motor, esquemaB, TablaHistorialInfobip));

        await HostE2E.InicializarAsync(motor, conexion, esquemaA);
        await HostE2E.InicializarAsync(motor, conexion, esquemaB);
    }

    [Theory]
    [MemberData(nameof(Motores))]
    public async Task MigrarSh_EsquemasDistintos_DebeSepararLineaComandoYMensajeria(
        MotorE2E motor)
    {
        SaltarSiNoDisponible(motor);
        migradores.ExigirGeneracion();

        await using EsquemasPruebaE2E esquemas = new(motor);
        using DirectorioTemporalE2E temporal = new();
        string conexion = CadenaConexion(motor);
        string proveedor = Proveedor(motor);
        string esquemaLineaComando = esquemas.Nuevo("dist_lc");
        string esquemaMensajeria = esquemas.Nuevo("dist_msj");
        string destinos = temporal.Escribir(
            "destinos.conf",
            $"{esquemaLineaComando} {esquemaMensajeria} infobip{Environment.NewLine}");

        // Por entorno: ni migrar.sh ni los migradores reciben la cadena como argumento.
        ResultadoProceso resultado = await MigrarSh.EjecutarAsync(
            migradores,
            ["--proveedor", proveedor, "--destinos", destinos],
            temporal.Ruta,
            entorno: new Dictionary<string, string> { ["PER_CONEXION"] = conexion });

        Assert.DoesNotContain("AVISO", resultado.Error, StringComparison.Ordinal);
        Assert.True(
            resultado.CodigoSalida == 0,
            $"La migración con esquemas distintos falló con código {resultado.CodigoSalida}."
            + Environment.NewLine
            + "STDOUT:"
            + Environment.NewLine
            + resultado.Salida
            + Environment.NewLine
            + "STDERR:"
            + Environment.NewLine
            + resultado.Error);

        int scriptsLineaComando = await ContarScriptsLineaComandoAsync(motor);
        int migracionesMensajeria = ContarMigraciones(motor, ComponenteMigracion.Mensajeria);
        int migracionesInfobip = ContarMigraciones(motor, ComponenteMigracion.Infobip);

        Assert.True(await ExisteTablaAsync(
            motor,
            esquemaLineaComando,
            "per_cola_comandos"));
        Assert.True(await ExisteTablaAsync(
            motor,
            esquemaLineaComando,
            "per_comandos_registrados"));
        Assert.Equal(
            scriptsLineaComando,
            (await LeerHistorialLineaComandoAsync(motor, esquemaLineaComando)).Count);
        Assert.False(await ExisteTablaAsync(
            motor,
            esquemaLineaComando,
            "per_mensajes"));
        Assert.False(await ExisteTablaAsync(
            motor,
            esquemaLineaComando,
            TablaHistorialMensajeria));
        Assert.False(await ExisteTablaAsync(
            motor,
            esquemaLineaComando,
            TablaHistorialInfobip));

        Assert.True(await ExisteTablaAsync(motor, esquemaMensajeria, "per_mensajes"));
        Assert.True(await ExisteTablaAsync(
            motor,
            esquemaMensajeria,
            "per_webhook_receipts_infobip"));
        Assert.Equal(
            migracionesMensajeria,
            (await LeerHistorialAsync(
                motor,
                esquemaMensajeria,
                TablaHistorialMensajeria)).Count);
        Assert.Equal(
            migracionesInfobip,
            (await LeerHistorialAsync(
                motor,
                esquemaMensajeria,
                TablaHistorialInfobip)).Count);
        Assert.False(await ExisteTablaAsync(
            motor,
            esquemaMensajeria,
            "per_cola_comandos"));
        Assert.False(await ExisteTablaAsync(
            motor,
            esquemaMensajeria,
            "per_comandos_registrados"));
        Assert.False(await ExisteTablaAsync(
            motor,
            esquemaMensajeria,
            TablaHistorialLineaComando));
    }

    [Theory]
    [MemberData(nameof(Motores))]
    public async Task MigrarSh_EsquemasDistintos_HostDebeArrancarYEscribirEnElDeMensajeria(
        MotorE2E motor)
    {
        SaltarSiNoDisponible(motor);
        migradores.ExigirGeneracion();

        await using EsquemasPruebaE2E esquemas = new(motor);
        using DirectorioTemporalE2E temporal = new();
        string conexion = CadenaConexion(motor);
        string proveedor = Proveedor(motor);
        string esquemaLineaComando = esquemas.Nuevo("host_lc");
        string esquemaMensajeria = esquemas.Nuevo("host_msj");
        string destinos = temporal.Escribir(
            "destinos.conf",
            $"{esquemaLineaComando} {esquemaMensajeria} infobip{Environment.NewLine}");

        ResultadoProceso resultado = await MigrarSh.EjecutarAsync(
            migradores,
            ["--proveedor", proveedor, "--conexion", conexion, "--destinos", destinos],
            temporal.Ruta);

        Assert.True(
            resultado.CodigoSalida == 0,
            $"La migración con esquemas distintos falló con código {resultado.CodigoSalida}."
            + Environment.NewLine
            + "STDOUT:"
            + Environment.NewLine
            + resultado.Salida
            + Environment.NewLine
            + "STDERR:"
            + Environment.NewLine
            + resultado.Error);

        await HostE2E.InicializarAsync(
            motor,
            conexion,
            esquemaLineaComando,
            esquemaMensajeria,
            proveedorHost => RegistrarMensajeAsync(
                proveedorHost,
                "e2e-esquemas-distintos"));

        Assert.True(await ExisteTablaAsync(motor, esquemaMensajeria, "per_mensajes"));
        Assert.False(await ExisteTablaAsync(motor, esquemaLineaComando, "per_mensajes"));
        Assert.Equal(
            1,
            await ContarMensajesAsync(
                motor,
                esquemaMensajeria,
                "e2e-esquemas-distintos"));
    }

    [Theory]
    [MemberData(nameof(Motores))]
    public async Task Arrancar_SinMigrar_DebeFallarConComandoMigrarSh(MotorE2E motor)
    {
        SaltarSiNoDisponible(motor);
        migradores.ExigirGeneracion();

        await using EsquemasPruebaE2E esquemas = new(motor);
        string conexion = CadenaConexion(motor);
        string esquema = esquemas.Nuevo("sin_migrar");
        await CrearEsquemaAsync(motor, esquema);

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => HostE2E.InicializarAsync(motor, conexion, esquema));

        Assert.Contains("./migrar.sh", error.Message);
        Assert.Equal(0, await ContarTablasAsync(motor, esquema));
    }

    private static async Task RegistrarMensajeAsync(
        IServiceProvider proveedor,
        string identificadorExterno)
    {
        using IServiceScope alcance = proveedor.CreateScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        string cuenta = $"cuenta_{identificadorExterno}";
        DAOCanalComunicacion canal = await contexto.CanalesComunicacion
            .SingleAsync(canalActual => canalActual.Canal == "whatsapp");

        contexto.CuentasCanal.Add(new DAOCuentaCanal
        {
            IDCanalComunicacion = canal.ID,
            Cuenta = cuenta,
            Descripcion = cuenta,
            Activa = true
        });
        await contexto.SaveChangesAsync();

        IRegistrarMensajeEntranteAplicacion registrar = alcance.ServiceProvider
            .GetRequiredService<IRegistrarMensajeEntranteAplicacion>();
        DTORegistrarMensajeEntranteRespuesta respuesta = await registrar.EjecutarAsync(
            new DTORegistrarMensajeEntranteSolicitud
            {
                Mensaje = new DTOMensajeEntrante
                {
                    Canal = "whatsapp",
                    Cuenta = cuenta,
                    IdentificadorParticipante = "3001234567",
                    TipoParticipante = "telefono",
                    TipoMensaje = "texto",
                    TelefonoOrigen = "3001234567",
                    TelefonoDestino = "6011234567",
                    Contenido = "mensaje e2e de esquemas distintos",
                    IdentificadorExternoMensaje = identificadorExterno,
                    FechaMensaje = DateTime.Now
                }
            },
            TestContext.Current.CancellationToken);

        Assert.True(respuesta.Registrado);
    }

    private static Task<long> ContarMensajesAsync(
        MotorE2E motor,
        string esquema,
        string identificadorExterno)
    {
        string tabla = motor == MotorE2E.PostgreSql
            ? $"\"{esquema}\".\"per_mensajes\""
            : $"[{esquema}].[per_mensajes]";

        return EscalarAsync(
            motor,
            $"SELECT COUNT(*) FROM {tabla} WHERE identificador_externo_mensaje = @identificador;",
            ("identificador", identificadorExterno));
    }

    private static int ContarMigraciones(MotorE2E motor, ComponenteMigracion componente)
    {
        MotorBaseDatosMigracion motorMigracion = motor == MotorE2E.PostgreSql
            ? MotorBaseDatosMigracion.PostgreSql
            : MotorBaseDatosMigracion.SqlServer;

        return new MigradorMensajeria()
            .ObtenerMigraciones(motorMigracion, componente)
            .Count;
    }

    private static async Task<int> ContarScriptsLineaComandoAsync(MotorE2E motor)
    {
        MotorBaseDatosLineaComando motorLineaComando = motor == MotorE2E.PostgreSql
            ? MotorBaseDatosLineaComando.PostgreSql
            : MotorBaseDatosLineaComando.SqlServer;

        // Un esquema inexistente devuelve todos los scripts embebidos como pendientes.
        string esquemaInexistente = $"test_e2e_esperados_{Guid.NewGuid():N}";
        MigradorLineaComando migrador = new(
            motorLineaComando,
            CadenaConexion(motor),
            esquemaInexistente);

        return (await migrador.ObtenerPendientesAsync()).Count;
    }

    private static async Task ConvertirEnV0Async(MotorE2E motor, string esquema)
    {
        // Deshace lo posterior al esquema v0 (columnas y datos añadidos por las
        // migraciones) para que el segundo destino sea una base v0 real.
        MotorBaseDatosMigracion motorMigracion = motor == MotorE2E.PostgreSql
            ? MotorBaseDatosMigracion.PostgreSql
            : MotorBaseDatosMigracion.SqlServer;
        MigradorMensajeria migrador = new();
        await migrador.MigrarHastaAsync(
            motorMigracion,
            CadenaConexion(motor),
            esquema,
            ComponenteMigracion.Mensajeria,
            "0001_CachedTokens");
        await migrador.MigrarHastaAsync(
            motorMigracion,
            CadenaConexion(motor),
            esquema,
            ComponenteMigracion.Infobip,
            "0000_Inicial");

        foreach (string tabla in new[]
        {
            TablaHistorialLineaComando,
            TablaHistorialMensajeria,
            TablaHistorialInfobip
        })
        {
            string sql = motor == MotorE2E.PostgreSql
                ? $"DROP TABLE IF EXISTS \"{esquema}\".\"{tabla}\" CASCADE;"
                : $"IF OBJECT_ID(N'[{esquema}].[{tabla}]', N'U') IS NOT NULL "
                  + $"DROP TABLE [{esquema}].[{tabla}];";
            await EjecutarAsync(motor, sql);
        }

        string quitarColumna = motor == MotorE2E.PostgreSql
            ? $"ALTER TABLE \"{esquema}\".\"{TablaInformacionTecnica}\" "
              + "DROP COLUMN IF EXISTS \"cached_tokens\";"
            : $"ALTER TABLE [{esquema}].[{TablaInformacionTecnica}] "
              + "DROP COLUMN [cached_tokens];";
        await EjecutarAsync(motor, quitarColumna);
    }
}
