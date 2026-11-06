using Comun;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba la migracion 0008: el estado de envio <c>bloqueado_ventana</c> y el
/// tipo de notificacion <c>envio_bloqueado_ventana</c>.
/// </summary>
public class Migracion0008VentanaWhatsAppTest
{
    private const string Migracion0007 = "0007_PreparacionArchivosYMedios";
    private const string Migracion0008 = "0008_VentanaWhatsApp";

    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0008_DebeSembrarEstadoYNotificacion(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                Migracion0007);

            Assert.Equal(0, await ContarEstadoBloqueadoAsync(motor, cadena, esquema));
            Assert.Equal(0, await ContarNotificacionBloqueadaAsync(motor, cadena, esquema));

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                Migracion0008);

            Assert.Equal(1, await ContarEstadoBloqueadoAsync(motor, cadena, esquema));
            Assert.Equal(1, await ContarNotificacionBloqueadaAsync(motor, cadena, esquema));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_estados_envio_mensaje")} "
                        + "WHERE id = 'bloqueado_ventana' "
                        + "AND descripcion = 'Bloqueado por la ventana de 24 h'"));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_notificacion_administrador")} "
                        + "WHERE id = 'envio_bloqueado_ventana' "
                        + "AND descripcion = 'Envío bloqueado por la ventana de 24 h'"));

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                Migracion0007);

            Assert.Equal(0, await ContarEstadoBloqueadoAsync(motor, cadena, esquema));
            Assert.Equal(0, await ContarNotificacionBloqueadaAsync(motor, cadena, esquema));
        });
    }

    private static Task<long> ContarEstadoBloqueadoAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        return AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_estados_envio_mensaje")} "
                + "WHERE id = 'bloqueado_ventana'");
    }

    private static Task<long> ContarNotificacionBloqueadaAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        return AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_notificacion_administrador")} "
                + "WHERE id = 'envio_bloqueado_ventana'");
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
