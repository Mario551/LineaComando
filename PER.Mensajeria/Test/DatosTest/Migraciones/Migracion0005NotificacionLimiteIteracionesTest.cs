using Comun;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba la migracion 0005: siembra el tipo de notificacion de limite de
/// iteraciones y lo elimina al revertir.
/// </summary>
public class Migracion0005NotificacionLimiteIteracionesTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0005_DebeAgregarTipoNotificacion(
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
                "0004_TiposNuevosYMensajeReferido");

            Assert.Equal(
                0,
                await ContarTipoAsync(motor, cadena, esquema));

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                "0005_NotificacionLimiteIteraciones");

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_notificacion_administrador")} "
                        + "WHERE id = @id AND descripcion = @descripcion",
                    ("id", "limite_iteraciones_alcanzado"),
                    ("descripcion", "Límite de iteraciones alcanzado")));

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                "0004_TiposNuevosYMensajeReferido");

            Assert.Equal(
                0,
                await ContarTipoAsync(motor, cadena, esquema));
        });
    }

    private static Task<long> ContarTipoAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        return AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_notificacion_administrador")} "
                + "WHERE id = @id",
            ("id", "limite_iteraciones_alcanzado"));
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
