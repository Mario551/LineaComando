using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba que la migracion 0002 añade los tipos de contenido que faltaban sin
/// alterar los archivos ya guardados con los tipos originales.
/// </summary>
public class Migracion0002TiposContenidoArchivoTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0002_SobreBase0001ConArchivos_DebeInsertarFilasYConservarIds(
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
                "0001_CachedTokens");

            long idCuenta = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_cuentas_canal"),
                "id_canal_comunicacion, cuenta, descripcion, activa",
                "1, 'prueba_0002', 'Cuenta de prueba', @activa",
                ("activa", true));

            long idConversacion = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_conversaciones"),
                "id_cuenta_canal, fecha_actualizacion",
                "@idCuenta, @fecha",
                ("idCuenta", idCuenta),
                ("fecha", DateTime.UtcNow));

            long idLinea = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_lineas_conversacion"),
                "id_conversacion, fecha_inicio, fecha_ultima_actividad, activa",
                "@idConversacion, @fecha, @fecha, @activa",
                ("idConversacion", idConversacion),
                ("fecha", DateTime.UtcNow),
                ("activa", true));

            long idMensaje = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_mensajes"),
                "id_linea_conversacion, id_tipo_mensaje, id_direccion_mensaje, "
                    + "fecha_mensaje, fecha_actualizacion",
                "@idLinea, 'texto', 'entrada', @fecha, @fecha",
                ("idLinea", idLinea),
                ("fecha", DateTime.UtcNow));

            string archivos = AyudasMigracionesTest.Calificado(
                motor,
                esquema,
                "per_archivos_mensaje");
            await InsertarYObtenerIdAsync(
                motor,
                cadena,
                archivos,
                "id_mensaje, id_tipo_contenido_archivo, ubicacion_archivo, proveedor_almacenamiento",
                "@idMensaje, 'image/jpeg', 'https://example.test/foto.jpg', 'prueba'",
                ("idMensaje", idMensaje));
            await InsertarYObtenerIdAsync(
                motor,
                cadena,
                archivos,
                "id_mensaje, id_tipo_contenido_archivo, ubicacion_archivo, proveedor_almacenamiento",
                "@idMensaje, 'application/pdf', 'https://example.test/documento.pdf', 'prueba'",
                ("idMensaje", idMensaje));

            Assert.Equal(6, await ContarTiposContenidoAsync(motor, cadena, esquema));

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                "0002_TiposContenidoArchivo");

            Assert.Equal(24, await ContarTiposContenidoAsync(motor, cadena, esquema));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {archivos} WHERE id_tipo_contenido_archivo = @tipo",
                    ("tipo", "image/jpeg")));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {archivos} WHERE id_tipo_contenido_archivo = @tipo",
                    ("tipo", "application/pdf")));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {CalificarHistorial(motor, esquema)} "
                        + "WHERE " + CalificarColumnaHistorial(motor) + " LIKE '%0002_TiposContenidoArchivo'"));
            IReadOnlyList<string> migraciones = migrador.ObtenerMigraciones(
                motor,
                ComponenteMigracion.Mensajeria);
            int indice0002 = migraciones
                .ToList()
                .IndexOf("0002_TiposContenidoArchivo");
            Assert.True(indice0002 >= 0);
            Assert.Equal(
                migraciones.Skip(indice0002 + 1),
                await migrador.ObtenerPendientesAsync(
                    motor,
                    cadena,
                    esquema,
                    ComponenteMigracion.Mensajeria));
        });
    }

    private static Task<long> ContarTiposContenidoAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        return AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_contenido_archivo")}");
    }

    private static async Task<long> InsertarYObtenerIdAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string tabla,
        string columnas,
        string valores,
        params (string Nombre, object Valor)[] parametros)
    {
        string sql = motor == MotorBaseDatosMigracion.PostgreSql
            ? $"INSERT INTO {tabla} ({columnas}) VALUES ({valores}) RETURNING id;"
            : $"INSERT INTO {tabla} ({columnas}) OUTPUT INSERTED.id VALUES ({valores});";

        return await AyudasMigracionesTest.EscalarAsync(motor, cadena, sql, parametros);
    }

    private static string CalificarHistorial(MotorBaseDatosMigracion motor, string esquema)
    {
        return AyudasMigracionesTest.Calificado(
            motor,
            esquema,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
    }

    private static string CalificarColumnaHistorial(MotorBaseDatosMigracion motor)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql ? "\"MigrationId\"" : "[MigrationId]";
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
