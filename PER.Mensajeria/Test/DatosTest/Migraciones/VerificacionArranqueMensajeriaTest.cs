using PER.Mensajeria.Datos.Esquema;
using PER.Mensajeria.Datos.Infobip.Esquema;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// El arranque de Mensajeria no crea tablas: solo verifica que las migraciones ya
/// esten aplicadas y, si falta alguna, indica como aplicarlas. Estas pruebas cubren
/// tanto el mensaje como el hecho de que la verificacion no escribe en la base.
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
            await new MigradorMensajeria().MigrarAsync(
                motor,
                cadena,
                esquema,
                incluirInfobip: false);
            await AyudasMigracionesTest.EjecutarAsync(
                motor,
                cadena,
                BorrarMigracion(motor, esquema, "0001_CachedTokens"));

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CrearInicializador(motor, cadena, esquema, incluirInfobip: false)
                    .InicializarAsync());

            Assert.Contains($"Faltan migraciones en el esquema '{esquema}'", error.Message);
            Assert.Contains("mensajeria: 0001_CachedTokens", error.Message);
            Assert.Contains("./migrar.sh", error.Message);
            Assert.DoesNotContain(cadena, error.Message);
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
            await new MigradorMensajeria().MigrarAsync(
                motor,
                cadena,
                esquema,
                incluirInfobip: true);
            List<string> tablasAntes = await AyudasMigracionesTest.LeerTablasAsync(
                motor,
                cadena,
                esquema);

            await CrearInicializador(motor, cadena, esquema, incluirInfobip: true)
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
                () => CrearInicializador(motor, cadena, esquema, incluirInfobip: false)
                    .InicializarAsync());

            IReadOnlyList<string> migraciones = new MigradorMensajeria().ObtenerMigraciones(
                motor,
                ComponenteMigracion.Mensajeria);
            Assert.Contains("Faltan migraciones en el esquema", error.Message);
            Assert.Contains($"mensajeria: {string.Join(", ", migraciones)}", error.Message);
            Assert.Empty(await AyudasMigracionesTest.LeerTablasAsync(motor, cadena, esquema));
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
                incluirInfobip: false,
                quitarCachedTokens: false);

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CrearInicializador(motor, cadena, esquema, incluirInfobip: false)
                    .InicializarAsync());

            Assert.Contains("Faltan migraciones en el esquema", error.Message);
            Assert.Contains("mensajeria: 0000_Inicial", error.Message);
            Assert.DoesNotContain(
                "per_migraciones_mensajeria",
                await AyudasMigracionesTest.LeerTablasAsync(motor, cadena, esquema));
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
            await new MigradorMensajeria().MigrarAsync(
                motor,
                cadena,
                esquema,
                incluirInfobip: false);

            await CrearInicializador(motor, cadena, esquema, incluirInfobip: false)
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
            await new MigradorMensajeria().MigrarAsync(
                motor,
                cadena,
                esquema,
                incluirInfobip: false);

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CrearInicializador(motor, cadena, esquema, incluirInfobip: true)
                    .InicializarAsync());

            Assert.Contains("Faltan migraciones en el esquema", error.Message);
            Assert.Contains("infobip: 0000_Inicial", error.Message);
        });
    }

    private static InicializadorEsquemaMensajeriaCompuesto CrearInicializador(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        bool incluirInfobip)
    {
        ConfiguracionInicializacionEsquemaMensajeria configuracion = new()
        {
            Proveedor = motor == MotorBaseDatosMigracion.PostgreSql
                ? ProveedorBaseDatosMensajeria.PostgreSql
                : ProveedorBaseDatosMensajeria.SqlServer,
            CadenaConexion = cadena,
            Esquema = esquema
        };

        IInicializadorModuloEsquemaMensajeria[] modulos = incluirInfobip
            ? [new InicializadorModuloEsquemaInfobip()]
            : [];

        return new InicializadorEsquemaMensajeriaCompuesto(configuracion, modulos);
    }

    private static string BorrarMigracion(
        MotorBaseDatosMigracion motor,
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

        return $"DELETE FROM {tabla} WHERE {columna} LIKE '%{migracion}';";
    }

    private static void SaltarSiNoDisponible(MotorBaseDatosMigracion motor)
    {
        Skip.If(
            !AyudasMigracionesTest.EstaDisponible(motor),
            $"El motor {motor} no esta disponible en esta maquina.");
    }
}
