using PER.Mensajeria.Datos.Esquema;
using PER.Mensajeria.Datos.Infobip.Esquema;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Pruebas de la verificacion que hace el arranque de Mensajeria. El arranque no debe
/// crear ni modificar nada: solo comprobar que las migraciones ya se aplicaron.
/// </summary>
public class VerificacionArranqueMensajeriaTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task ArrancarMensajeria_ConPendientes_DebeFallarConMensaje(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: true);
            await BorrarMigracionDelHistorialAsync(motor, cadena, esquema, "0001_CachedTokens");

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CrearVerificacion(motor, cadena, esquema, incluirModuloInfobip: false)
                    .InicializarAsync());

            Assert.Contains($"'{esquema}'", error.Message, StringComparison.Ordinal);
            Assert.Contains("mensajeria: 0001_CachedTokens", error.Message, StringComparison.Ordinal);
            Assert.Contains("./migrar.sh", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(cadena, error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("Password", error.Message, StringComparison.OrdinalIgnoreCase);
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task ArrancarMensajeria_AlDia_DebeArrancarSinCrearNada(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: true);
            List<string> tablasAntes = await AyudasMigracionesTest.LeerTablasAsync(
                motor,
                cadena,
                esquema);

            await CrearVerificacion(motor, cadena, esquema, incluirModuloInfobip: true)
                .InicializarAsync();

            List<string> tablasDespues = await AyudasMigracionesTest.LeerTablasAsync(
                motor,
                cadena,
                esquema);
            Assert.Equal(tablasAntes, tablasDespues);
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task ArrancarMensajeria_EsquemaVacio_NoDebeCrearNada(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CrearVerificacion(motor, cadena, esquema, incluirModuloInfobip: false)
                    .InicializarAsync());

            IReadOnlyList<string> migraciones = new MigradorMensajeria().ObtenerMigraciones(
                motor,
                ComponenteMigracion.Mensajeria);
            Assert.Contains("mensajeria: 0000_Inicial", error.Message, StringComparison.Ordinal);
            Assert.Contains(
                $"mensajeria: {string.Join(", ", migraciones)}",
                error.Message,
                StringComparison.Ordinal);

            List<string> tablas = await AyudasMigracionesTest.LeerTablasAsync(
                motor,
                cadena,
                esquema);
            Assert.Empty(tablas);
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task ArrancarMensajeria_BaseV0SinHistorial_NoDebeEscribir(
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

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CrearVerificacion(motor, cadena, esquema, incluirModuloInfobip: true)
                    .InicializarAsync());

            Assert.Contains("mensajeria: 0000_Inicial", error.Message, StringComparison.Ordinal);
            Assert.Contains("./migrar.sh", error.Message, StringComparison.Ordinal);

            List<string> tablas = await AyudasMigracionesTest.LeerTablasAsync(
                motor,
                cadena,
                esquema);
            Assert.DoesNotContain("per_migraciones_mensajeria", tablas);
            Assert.DoesNotContain("per_migraciones_infobip", tablas);
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Arrancar_SinModuloInfobip_NoDebeExigirlo(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false);

            await CrearVerificacion(motor, cadena, esquema, incluirModuloInfobip: false)
                .InicializarAsync();
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Arrancar_ConModuloInfobipSinMigrar_DebeFallar(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false);

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CrearVerificacion(motor, cadena, esquema, incluirModuloInfobip: true)
                    .InicializarAsync());

            Assert.Contains("infobip: 0000_Inicial", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("mensajeria:", error.Message, StringComparison.Ordinal);
        });
    }

    private static InicializadorEsquemaMensajeriaCompuesto CrearVerificacion(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        bool incluirModuloInfobip)
    {
        ConfiguracionInicializacionEsquemaMensajeria configuracion = new()
        {
            Proveedor = motor == MotorBaseDatosMigracion.PostgreSql
                ? ProveedorBaseDatosMensajeria.PostgreSql
                : ProveedorBaseDatosMensajeria.SqlServer,
            CadenaConexion = cadena,
            Esquema = esquema
        };
        IInicializadorModuloEsquemaMensajeria[] modulos = incluirModuloInfobip
            ? [new InicializadorModuloEsquemaInfobip()]
            : [];

        return new InicializadorEsquemaMensajeriaCompuesto(configuracion, modulos);
    }

    private static Task BorrarMigracionDelHistorialAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        string migracion)
    {
        string columna = motor == MotorBaseDatosMigracion.PostgreSql
            ? "\"MigrationId\""
            : "[MigrationId]";
        string tabla = AyudasMigracionesTest.Calificado(
            motor,
            esquema,
            OpcionesContextoMigracion.TablaHistorialMensajeria);

        return AyudasMigracionesTest.EjecutarAsync(
            motor,
            cadena,
            $"DELETE FROM {tabla} WHERE {columna} LIKE '%{migracion}';");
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
}
