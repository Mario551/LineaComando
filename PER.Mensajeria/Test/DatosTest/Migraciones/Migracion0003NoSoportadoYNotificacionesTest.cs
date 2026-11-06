using Comun;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba que la migracion 0003 siembra el tipo de mensaje no soportado y los
/// catalogos de notificacion, crea las tablas nuevas y conserva los mensajes previos.
/// </summary>
public class Migracion0003NoSoportadoYNotificacionesTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0003_DebeSembrarNoSoportadoYCrearNotificaciones(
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
                "0002_TiposContenidoArchivo");

            long idCuenta = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_cuentas_canal"),
                "id_canal_comunicacion, cuenta, descripcion, activa",
                "1, 'prueba_0003', 'Cuenta de prueba', @activa",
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
                    + "contenido, fecha_mensaje, fecha_actualizacion",
                "@idLinea, 'texto', 'entrada', 'mensaje previo', @fecha, @fecha",
                ("idLinea", idLinea),
                ("fecha", DateTime.UtcNow));

            Assert.Equal(6, await ContarAsync(motor, cadena, esquema, "per_tipos_mensaje"));

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                "0003_NoSoportadoYNotificaciones");

            Assert.Equal(7, await ContarAsync(motor, cadena, esquema, "per_tipos_mensaje"));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_mensaje")} "
                        + "WHERE id = @id AND descripcion = @descripcion",
                    ("id", "no_soportado"),
                    ("descripcion", "No soportado")));

            Assert.Equal(
                1,
                await ContarAsync(motor, cadena, esquema, "per_tipos_notificacion_administrador"));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_notificacion_administrador")} "
                        + "WHERE id = @id",
                    ("id", "mensaje_no_soportado")));
            Assert.Equal(
                4,
                await ContarAsync(motor, cadena, esquema, "per_estados_notificacion_administrador"));
            foreach (string estado in new[] { "pendiente", "en_proceso", "enviada", "fallida" })
            {
                Assert.Equal(
                    1,
                    await AyudasMigracionesTest.EscalarAsync(
                        motor,
                        cadena,
                        $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_estados_notificacion_administrador")} "
                            + "WHERE id = @id",
                        ("id", estado)));
            }

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_mensajes")} "
                        + "WHERE id = @id AND id_tipo_mensaje = @tipo AND contenido = @contenido",
                    ("id", idMensaje),
                    ("tipo", "texto"),
                    ("contenido", "mensaje previo")));

            long idNotificacion = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_notificaciones_administrador"),
                "id_tipo_notificacion_administrador, id_estado_notificacion_administrador, "
                    + "id_conversacion, id_mensaje, resumen",
                "'mensaje_no_soportado', 'pendiente', @idConversacion, @idMensaje, 'Mensaje UNSUPPORTED'",
                ("idConversacion", idConversacion),
                ("idMensaje", idMensaje));

            Assert.Equal(
                0,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT intentos FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_notificaciones_administrador")} "
                        + "WHERE id = @id",
                    ("id", idNotificacion)));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_notificaciones_administrador")} "
                        + "WHERE id = @id AND fecha_creacion IS NOT NULL",
                    ("id", idNotificacion)));

            await InsertarDatoAsync(motor, esquema, idNotificacion, 1, "tipo", "UNSUPPORTED");
            await InsertarDatoAsync(motor, esquema, idNotificacion, 2, "mensaje_infobip", "abc-123");

            Assert.Equal(
                2,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_datos_notificacion_administrador")} "
                        + "WHERE id_notificacion_administrador = @id",
                    ("id", idNotificacion)));
        });
    }

    private static Task<long> ContarAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        string tabla)
    {
        return AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, tabla)}");
    }

    private static Task InsertarDatoAsync(
        MotorBaseDatosMigracion motor,
        string esquema,
        long idNotificacion,
        int orden,
        string clave,
        string valor)
    {
        return MigracionesPrueba.EjecutarAsync(
            motor,
            $"INSERT INTO {AyudasMigracionesTest.Calificado(motor, esquema, "per_datos_notificacion_administrador")} "
                + "(id_notificacion_administrador, orden, clave, valor) "
                + "VALUES (@id, @orden, @clave, @valor)",
            ("id", idNotificacion),
            ("orden", orden),
            ("clave", clave),
            ("valor", valor));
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
