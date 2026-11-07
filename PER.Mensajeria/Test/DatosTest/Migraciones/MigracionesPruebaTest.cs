using Comun;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba el contrato de la utilidad comun de las pruebas con base de datos: ciclo
/// de vida del esquema, conservacion opcional y migraciones hasta un punto concreto.
/// </summary>
public class MigracionesPruebaTest
{
    public static IEnumerable<object[]> Motores => MigracionesPrueba.Motores;

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigracionesPrueba_Dispose_DebeEliminarEsquema(
        MotorBaseDatosMigracion motor)
    {
        EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
            motor,
            "dispose");

        Assert.True(await MigracionesPrueba.ExisteEsquemaAsync(motor, esquema.Esquema));

        await esquema.DisposeAsync();

        Assert.False(await MigracionesPrueba.ExisteEsquemaAsync(motor, esquema.Esquema));
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigracionesPrueba_DisposeTrasFallo_DebeEliminarEsquema(
        MotorBaseDatosMigracion motor)
    {
        EsquemaPruebaMensajeria? esquema = null;

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using EsquemaPruebaMensajeria creado = await MigracionesPrueba.CrearAsync(
                motor,
                "fallo");
            esquema = creado;
            Assert.True(await MigracionesPrueba.ExisteEsquemaAsync(motor, creado.Esquema));
            throw new InvalidOperationException("Fallo intencional de la prueba.");
        });

        Assert.NotNull(esquema);
        Assert.False(await MigracionesPrueba.ExisteEsquemaAsync(motor, esquema!.Esquema));
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task ConEsquema_FalloDelCuerpo_DebeEliminarEsquemaYConservarElError(
        MotorBaseDatosMigracion motor)
    {
        MigracionesPrueba.SaltarSiNoDisponible(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();
        await AyudasMigracionesTest.CrearEsquemaAsync(motor, esquema);

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
            {
                await Task.Yield();
                throw new InvalidOperationException("Fallo intencional del cuerpo.");
            }));

        Assert.Contains("Fallo intencional del cuerpo", error.Message, StringComparison.Ordinal);
        Assert.False(await MigracionesPrueba.ExisteEsquemaAsync(motor, esquema));
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigracionesPrueba_ConservarEsquemas_NoDebeEliminar(
        MotorBaseDatosMigracion motor)
    {
        EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
            motor,
            "conservar",
            conservarEsquema: true);

        try
        {
            await esquema.DisposeAsync();
            Assert.True(await MigracionesPrueba.ExisteEsquemaAsync(motor, esquema.Esquema));
        }
        finally
        {
            await MigracionesPrueba.EliminarEsquemaAsync(
                motor,
                esquema.Esquema,
                forzar: true);
        }

        Assert.False(await MigracionesPrueba.ExisteEsquemaAsync(motor, esquema.Esquema));
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigrarHasta_DebeDejarLaBaseEnLaMigracionPedida(
        MotorBaseDatosMigracion motor)
    {
        await using EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
            motor,
            "hasta",
            migracionDestino: "0000_Inicial");
        MigradorMensajeria migrador = new();

        IReadOnlyList<string> pendientes = await migrador.ObtenerPendientesAsync(
            motor,
            esquema.ConnectionStringBase,
            esquema.Esquema,
            ComponenteMigracion.Mensajeria);

        Assert.Contains("0001_CachedTokens", pendientes);
        Assert.False(await MigracionesPrueba.ColumnaExisteAsync(
            motor,
            esquema.Esquema,
            "per_informacion_tecnica_llamadas_ia_linea_conversacion",
            "cached_tokens"));

        await MigracionesPrueba.AplicarHastaAsync(
            motor,
            esquema.Esquema,
            "0001_CachedTokens");

        IReadOnlyList<string> migraciones = migrador.ObtenerMigraciones(
            motor,
            ComponenteMigracion.Mensajeria);
        int indiceCachedTokens = migraciones
            .ToList()
            .IndexOf("0001_CachedTokens");
        Assert.True(indiceCachedTokens >= 0);
        Assert.Equal(
            migraciones.Skip(indiceCachedTokens + 1),
            await migrador.ObtenerPendientesAsync(
                motor,
                esquema.ConnectionStringBase,
                esquema.Esquema,
                ComponenteMigracion.Mensajeria));
        Assert.True(await MigracionesPrueba.ColumnaExisteAsync(
            motor,
            esquema.Esquema,
            "per_informacion_tecnica_llamadas_ia_linea_conversacion",
            "cached_tokens"));

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => MigracionesPrueba.AplicarHastaAsync(
                motor,
                esquema.Esquema,
                "9999_NoExiste"));
        Assert.Contains("9999_NoExiste", error.Message, StringComparison.Ordinal);
    }
}
