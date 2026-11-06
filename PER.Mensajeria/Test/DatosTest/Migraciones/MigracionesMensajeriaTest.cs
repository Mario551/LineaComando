using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using PER.Mensajeria.Datos.Infobip.Migraciones;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

public class MigracionesMensajeriaTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigrarMensajeria_BaseVacia_DebeAplicarInicialYCachedTokens(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false);

            Assert.Equal(1, await ContarColumnaCachedTokensAsync(motor, cadena, esquema));
            Assert.Equal(
                ContarMigracionesEsperadas(motor, ComponenteMigracion.Mensajeria),
                await ContarHistorialAsync(motor, cadena, esquema));

            foreach ((string tabla, long filas) in FilasSembradasEsperadas(motor))
            {
                Assert.Equal(
                    filas,
                    await AyudasMigracionesTest.EscalarAsync(
                        motor,
                        cadena,
                        $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, tabla)}"));
            }

            Assert.Empty(await migrador.ObtenerPendientesAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigrarMensajeria_BaseVacia_DebePermitirInsertarCanalNuevo(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false);

            string tabla = AyudasMigracionesTest.Calificado(
                motor,
                esquema,
                "per_canales_comunicacion");
            await AyudasMigracionesTest.EjecutarAsync(
                motor,
                cadena,
                $"INSERT INTO {tabla} (canal, descripcion) VALUES ('telegram', 'Telegram');");

            long id = await AyudasMigracionesTest.EscalarAsync(
                motor,
                cadena,
                $"SELECT id FROM {tabla} WHERE canal = 'telegram'");

            Assert.True(id > 3, $"El id asignado al canal nuevo debe ser mayor que 3, pero fue {id}.");
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigrarMensajeria_BaseV0Completa_DebeMarcarLineaBaseYAplicarSolo0001(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            await AyudasMigracionesTest.CrearEsquemaV0Async(
                motor,
                esquema,
                incluirInfobip: false,
                quitarCachedTokens: true);
            await AyudasMigracionesTest.EjecutarAsync(
                motor,
                cadena,
                $"INSERT INTO {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_mensaje")} (id, descripcion) VALUES ('prueba_v0', 'Prueba V0');");

            MigradorMensajeria migrador = new();

            // La verificacion es de solo lectura: sin escribir la linea base, 0000_Inicial
            // sigue pendiente aunque el esquema v0 ya este completo.
            Assert.Equal(
                MigracionesEsperadas(motor, ComponenteMigracion.Mensajeria),
                await migrador.ObtenerPendientesAsync(
                    motor,
                    cadena,
                    esquema,
                    ComponenteMigracion.Mensajeria));

            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false);

            Assert.Equal(1, await ContarColumnaCachedTokensAsync(motor, cadena, esquema));
            Assert.Equal(
                ContarMigracionesEsperadas(motor, ComponenteMigracion.Mensajeria),
                await ContarHistorialAsync(motor, cadena, esquema));
            Assert.Empty(await migrador.ObtenerPendientesAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_mensaje")} WHERE id = 'prueba_v0'"));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigrarMensajeria_EsquemaIncompleto_DebeFallar(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            await AyudasMigracionesTest.CrearEsquemaAsync(motor, esquema);
            await AyudasMigracionesTest.EjecutarAsync(
                motor,
                cadena,
                $"CREATE TABLE {AyudasMigracionesTest.Calificado(motor, esquema, "per_canales_comunicacion")} (id INTEGER NOT NULL);");

            MigradorMensajeria migrador = new();
            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false));

            Assert.Contains("esta incompleto", error.Message);
            Assert.Contains("per_mensajes", error.Message);

            List<string> tablas = await AyudasMigracionesTest.LeerTablasAsync(motor, cadena, esquema);

            // EF crea la tabla de historial antes de comprobar la linea base. Lo que debe
            // quedar garantizado es que no se aplico ninguna migracion del componente.
            Assert.Equal(
                1,
                tablas.Count(tabla => !string.Equals(
                    tabla,
                    "per_migraciones_mensajeria",
                    StringComparison.OrdinalIgnoreCase)));

            if (tablas.Contains("per_migraciones_mensajeria", StringComparer.OrdinalIgnoreCase))
            {
                Assert.Equal(0, await ContarHistorialAsync(motor, cadena, esquema));
            }
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigrarMensajeria_SegundaEjecucion_NoDebeAplicarNada(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false);

            IReadOnlyList<string> pendientes = await migrador.ObtenerPendientesAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria);
            Assert.Empty(pendientes);

            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false);

            Assert.Empty(await migrador.ObtenerPendientesAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria));
            Assert.Equal(
                ContarMigracionesEsperadas(motor, ComponenteMigracion.Mensajeria),
                await ContarHistorialAsync(motor, cadena, esquema));
            Assert.Equal(1, await ContarColumnaCachedTokensAsync(motor, cadena, esquema));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigrarMensajeria_DosEsquemasMismaBase_DebenSerIndependientes(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquemaA = AyudasMigracionesTest.NuevoEsquema();
        string esquemaB = AyudasMigracionesTest.NuevoEsquema();

        try
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquemaA, incluirInfobip: false);
            await migrador.MigrarAsync(motor, cadena, esquemaB, incluirInfobip: false);

            foreach (string esquema in new[] { esquemaA, esquemaB })
            {
                Assert.Equal(
                    ContarMigracionesEsperadas(motor, ComponenteMigracion.Mensajeria),
                    await ContarHistorialAsync(motor, cadena, esquema));
                Assert.Equal(
                    1,
                    await AyudasMigracionesTest.EscalarAsync(
                        motor,
                        cadena,
                        """
                        SELECT COUNT(*)
                        FROM INFORMATION_SCHEMA.TABLES
                        WHERE TABLE_SCHEMA = @esquema
                          AND TABLE_NAME = 'per_mensajes'
                        """,
                        ("esquema", esquema)));
            }
        }
        finally
        {
            await AyudasMigracionesTest.EliminarEsquemaAsync(motor, esquemaA);
            await AyudasMigracionesTest.EliminarEsquemaAsync(motor, esquemaB);
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigrarMensajeria_SinInfobip_NoDebeCrearTablasInfobip(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false);

            List<string> tablas = await AyudasMigracionesTest.LeerTablasAsync(motor, cadena, esquema);
            Assert.DoesNotContain(tablas, tabla => tabla.EndsWith("_infobip", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain("per_migraciones_infobip", tablas);
            Assert.Contains("per_migraciones_mensajeria", tablas);
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigrarInfobip_BaseV0Completa_DebeMarcarLineaBase(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            await AyudasMigracionesTest.CrearEsquemaV0Async(
                motor,
                esquema,
                incluirInfobip: true,
                quitarCachedTokens: true);

            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: true);

            Assert.Empty(await migrador.ObtenerPendientesAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria));
            Assert.Empty(await migrador.ObtenerPendientesAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Infobip));
            Assert.Equal(
                ContarMigracionesEsperadas(motor, ComponenteMigracion.Mensajeria),
                await ContarHistorialAsync(motor, cadena, esquema));
            Assert.Equal(
                ContarMigracionesEsperadas(motor, ComponenteMigracion.Infobip),
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_migraciones_infobip")}"));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Inicial_DebeSerEquivalenteAScriptsV0(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquemaMigrado = AyudasMigracionesTest.NuevoEsquema();
        string esquemaV0 = AyudasMigracionesTest.NuevoEsquema();

        try
        {
            await AyudasMigracionesTest.MigrarSoloInicialAsync(motor, esquemaMigrado);
            await AyudasMigracionesTest.CrearEsquemaV0Async(
                motor,
                esquemaV0,
                incluirInfobip: true,
                quitarCachedTokens: true);

            await ComparadorEsquema.CompararAsync(motor, cadena, esquemaV0, esquemaMigrado);
        }
        finally
        {
            await AyudasMigracionesTest.EliminarEsquemaAsync(motor, esquemaMigrado);
            await AyudasMigracionesTest.EliminarEsquemaAsync(motor, esquemaV0);
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migraciones_Completas_DebenSerEquivalentesAInicializadorActual(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquemaMigrado = AyudasMigracionesTest.NuevoEsquema();
        string esquemaV0 = AyudasMigracionesTest.NuevoEsquema();

        try
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquemaMigrado,
                ComponenteMigracion.Mensajeria,
                "0001_CachedTokens");
            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquemaMigrado,
                ComponenteMigracion.Infobip,
                "0000_Inicial");
            await AyudasMigracionesTest.CrearEsquemaV0Async(
                motor,
                esquemaV0,
                incluirInfobip: true,
                quitarCachedTokens: false);

            await ComparadorEsquema.CompararAsync(motor, cadena, esquemaV0, esquemaMigrado);
        }
        finally
        {
            await AyudasMigracionesTest.EliminarEsquemaAsync(motor, esquemaMigrado);
            await AyudasMigracionesTest.EliminarEsquemaAsync(motor, esquemaV0);
        }
    }

    /// <summary>
    /// Filas sembradas de cada catalogo segun el modelo de diseno del contexto de migracion.
    /// Se derivan de <c>HasData</c> para que la prueba cubra tambien las tablas que se
    /// añadan en fases futuras.
    /// </summary>
    private static IReadOnlyDictionary<string, long> FilasSembradasEsperadas(
        MotorBaseDatosMigracion motor)
    {
        using DbContext contexto = CrearContexto(motor);
        IModel modelo = contexto.GetService<IDesignTimeModel>().Model;
        Dictionary<string, long> filas = new(StringComparer.Ordinal);

        foreach (IEntityType entidad in modelo.GetEntityTypes())
        {
            string? tabla = entidad.GetTableName();
            long sembradas = entidad.GetSeedData().LongCount();

            if (string.IsNullOrWhiteSpace(tabla) || sembradas == 0)
            {
                continue;
            }

            filas[tabla] = sembradas;
        }

        // El calculo no debe quedar vacio en silencio si falla la lectura del modelo.
        Assert.Contains("per_tipos_mensaje", filas.Keys);
        Assert.Contains("per_tipos_contenido_archivo", filas.Keys);

        return filas;
    }

    private static DbContext CrearContexto(MotorBaseDatosMigracion motor)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptionsBuilder<ContextoMigracionMensajeriaPostgreSql> builder = new();
            OpcionesContextoMigracion.Configurar(
                builder,
                motor,
                "Host=localhost;Database=per_mensajeria_migraciones",
                null,
                OpcionesContextoMigracion.TablaHistorialMensajeria);
            return new ContextoMigracionMensajeriaPostgreSql(builder.Options, null);
        }

        DbContextOptionsBuilder<ContextoMigracionMensajeriaSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            "Server=localhost",
            null,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
        return new ContextoMigracionMensajeriaSqlServer(builderSqlServer.Options, null);
    }

    private static void SaltarSiNoDisponible(MotorBaseDatosMigracion motor)
    {
        if (motor == MotorBaseDatosMigracion.SqlServer)
        {
            Skip.If(
                !AyudasMigracionesTest.EstaDisponible(motor),
                "SQL Server no esta disponible en esta maquina.");
            return;
        }

        Assert.True(
            AyudasMigracionesTest.EstaDisponible(motor),
            "PostgreSQL no responde en esta maquina.");
    }

    private static IReadOnlyList<string> MigracionesEsperadas(
        MotorBaseDatosMigracion motor,
        ComponenteMigracion componente)
    {
        return new MigradorMensajeria().ObtenerMigraciones(motor, componente);
    }

    private static int ContarMigracionesEsperadas(
        MotorBaseDatosMigracion motor,
        ComponenteMigracion componente)
    {
        return MigracionesEsperadas(motor, componente).Count;
    }

    private static Task<long> ContarColumnaCachedTokensAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        return AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            """
            SELECT COUNT(*)
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @esquema
              AND TABLE_NAME = 'per_informacion_tecnica_llamadas_ia_linea_conversacion'
              AND COLUMN_NAME = 'cached_tokens'
            """,
            ("esquema", esquema));
    }

    private static Task<long> ContarHistorialAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        return AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_migraciones_mensajeria")}");
    }
}
