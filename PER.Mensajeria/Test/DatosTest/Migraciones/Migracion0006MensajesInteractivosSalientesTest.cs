using System.Data.Common;
using Comun;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba la migracion 0006: mensajes interactivos salientes, sus opciones, el
/// enlace de la respuesta con la opcion elegida y los catalogos añadidos.
/// </summary>
public class Migracion0006MensajesInteractivosSalientesTest
{
    private static readonly string[] TablasNuevas =
    [
        "per_mensajes_interactivos",
        "per_opciones_mensaje"
    ];

    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0006_SobreBase0005ConRespuestas_DebeCrearInteractivosYOpciones(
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
                "0005_NotificacionLimiteIteraciones");

            long idLinea = await CrearLineaAsync(motor, cadena, esquema);
            long idMensaje = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "con respuesta");
            long idRespuesta = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_respuestas_interactivas_mensaje"),
                "id_mensaje, identificador_opcion, titulo_opcion, descripcion_opcion",
                "@idMensaje, 'opcion_previa', 'Opcion previa', 'Descripcion previa'",
                ("idMensaje", idMensaje));

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                "0006_MensajesInteractivosSalientes");

            foreach (string tabla in TablasNuevas)
            {
                Assert.True(
                    await TablaExisteAsync(motor, esquema, tabla),
                    $"No se creo la tabla {tabla}.");
            }

            Assert.True(
                await MigracionesPrueba.ColumnaExisteAsync(
                    motor,
                    esquema,
                    "per_respuestas_interactivas_mensaje",
                    "id_opcion_mensaje"));

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_respuestas_interactivas_mensaje")} "
                        + "WHERE id = @id AND id_opcion_mensaje IS NULL",
                    ("id", idRespuesta)));

            Assert.Equal(
                1,
                await ContarTipoMensajeAsync(motor, cadena, esquema, "botones", "Botones"));
            Assert.Equal(
                1,
                await ContarTipoMensajeAsync(motor, cadena, esquema, "lista", "Lista"));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_entrada_contexto_ia")} "
                        + "WHERE id = @id AND descripcion = @descripcion",
                    ("id", "resultado_validacion_salida"),
                    ("descripcion", "Resultado de validación de salida")));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0006_Opciones_IdentificadorUnicoPorMensaje(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            long idLinea = await MigrarYCrearLineaAsync(motor, cadena, esquema);
            long idMensaje1 = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "primero");
            long idMensaje2 = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "segundo");

            await InsertarOpcionAsync(motor, esquema, idMensaje1, 1, "repetida", "Primera");

            await Assert.ThrowsAnyAsync<DbException>(() =>
                InsertarOpcionAsync(motor, esquema, idMensaje1, 2, "repetida", "Segunda"));

            await InsertarOpcionAsync(motor, esquema, idMensaje2, 1, "repetida", "Otra");

            Assert.Equal(
                2,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_opciones_mensaje")} "
                        + "WHERE identificador = @identificador "
                        + "AND id_mensaje IN (@idMensaje1, @idMensaje2)",
                    ("identificador", "repetida"),
                    ("idMensaje1", idMensaje1),
                    ("idMensaje2", idMensaje2)));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0006_RespuestaConOpcion_DebeGuardarse(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            long idLinea = await MigrarYCrearLineaAsync(motor, cadena, esquema);
            long idMensaje = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "interactivo");
            long idOpcion = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_opciones_mensaje"),
                "id_mensaje, orden, identificador, titulo",
                "@idMensaje, 1, 'elegida', 'Elegida'",
                ("idMensaje", idMensaje));

            long idRespuesta = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_respuestas_interactivas_mensaje"),
                "id_mensaje, id_opcion_mensaje, identificador_opcion, titulo_opcion",
                "@idMensaje, @idOpcion, 'elegida', 'Elegida'",
                ("idMensaje", idMensaje),
                ("idOpcion", idOpcion));

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_respuestas_interactivas_mensaje")} "
                        + "WHERE id = @id AND id_opcion_mensaje = @idOpcion",
                    ("id", idRespuesta),
                    ("idOpcion", idOpcion)));

            long idMensajeSinOpcion = await InsertarMensajeAsync(
                motor,
                cadena,
                esquema,
                idLinea,
                "sin opcion");

            await Assert.ThrowsAnyAsync<DbException>(() => InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_respuestas_interactivas_mensaje"),
                "id_mensaje, id_opcion_mensaje, identificador_opcion",
                "@idMensaje, @idOpcion, 'inexistente'",
                ("idMensaje", idMensajeSinOpcion),
                ("idOpcion", idOpcion + 100000)));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0006_Down_DebeVolverA0005(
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
                "0006_MensajesInteractivosSalientes");

            long idLinea = await CrearLineaAsync(motor, cadena, esquema);
            long idMensaje = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "con datos");
            long idInteractivo = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_mensajes_interactivos"),
                "id_mensaje, encabezado, pie, texto_boton",
                "@idMensaje, 'Encabezado', 'Pie', 'Abrir'",
                ("idMensaje", idMensaje));
            long idOpcion = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_opciones_mensaje"),
                "id_mensaje, orden, seccion, identificador, titulo, descripcion",
                "@idMensaje, 1, 'Seccion', 'opcion', 'Opcion', 'Descripcion'",
                ("idMensaje", idMensaje));
            await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_respuestas_interactivas_mensaje"),
                "id_mensaje, id_opcion_mensaje, identificador_opcion",
                "@idMensaje, @idOpcion, 'opcion'",
                ("idMensaje", idMensaje),
                ("idOpcion", idOpcion));

            Assert.NotEqual(0, idInteractivo);
            Assert.NotEqual(0, idOpcion);

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                "0005_NotificacionLimiteIteraciones");

            foreach (string tabla in TablasNuevas)
            {
                Assert.False(
                    await TablaExisteAsync(motor, esquema, tabla),
                    $"La tabla {tabla} deberia haberse eliminado.");
            }

            Assert.False(
                await MigracionesPrueba.ColumnaExisteAsync(
                    motor,
                    esquema,
                    "per_respuestas_interactivas_mensaje",
                    "id_opcion_mensaje"));

            Assert.Equal(
                0,
                await ContarTipoMensajeAsync(motor, cadena, esquema, "botones", "Botones"));
            Assert.Equal(
                0,
                await ContarTipoMensajeAsync(motor, cadena, esquema, "lista", "Lista"));
            Assert.Equal(
                0,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_entrada_contexto_ia")} "
                        + "WHERE id = @id",
                    ("id", "resultado_validacion_salida")));
        });
    }

    private static async Task<long> MigrarYCrearLineaAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        MigradorMensajeria migrador = new();
        await migrador.MigrarHastaAsync(
            motor,
            cadena,
            esquema,
            ComponenteMigracion.Mensajeria,
            "0006_MensajesInteractivosSalientes");
        return await CrearLineaAsync(motor, cadena, esquema);
    }

    private static async Task<long> CrearLineaAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        long idCuenta = await InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_cuentas_canal"),
            "id_canal_comunicacion, cuenta, descripcion, activa",
            "1, 'prueba_0006', 'Cuenta de prueba', @activa",
            ("activa", true));

        long idConversacion = await InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_conversaciones"),
            "id_cuenta_canal, fecha_actualizacion",
            "@idCuenta, @fecha",
            ("idCuenta", idCuenta),
            ("fecha", DateTime.UtcNow));

        return await InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_lineas_conversacion"),
            "id_conversacion, fecha_inicio, fecha_ultima_actividad, activa",
            "@idConversacion, @fecha, @fecha, @activa",
            ("idConversacion", idConversacion),
            ("fecha", DateTime.UtcNow),
            ("activa", true));
    }

    private static Task<long> InsertarMensajeAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        long idLinea,
        string contenido)
    {
        return InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_mensajes"),
            "id_linea_conversacion, id_tipo_mensaje, id_direccion_mensaje, "
                + "contenido, fecha_mensaje, fecha_actualizacion",
            "@idLinea, 'texto', 'salida', @contenido, @fecha, @fecha",
            ("idLinea", idLinea),
            ("contenido", contenido),
            ("fecha", DateTime.UtcNow));
    }

    private static Task InsertarOpcionAsync(
        MotorBaseDatosMigracion motor,
        string esquema,
        long idMensaje,
        int orden,
        string identificador,
        string titulo)
    {
        return EjecutarAsync(
            motor,
            esquema,
            $"INSERT INTO {AyudasMigracionesTest.Calificado(motor, esquema, "per_opciones_mensaje")} "
                + "(id_mensaje, orden, identificador, titulo) VALUES (@idMensaje, @orden, @identificador, @titulo);",
            ("idMensaje", idMensaje),
            ("orden", orden),
            ("identificador", identificador),
            ("titulo", titulo));
    }

    private static Task<long> ContarTipoMensajeAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        string id,
        string descripcion)
    {
        return AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_mensaje")} "
                + "WHERE id = @id AND descripcion = @descripcion",
            ("id", id),
            ("descripcion", descripcion));
    }

    private static async Task<bool> TablaExisteAsync(
        MotorBaseDatosMigracion motor,
        string esquema,
        string tabla)
    {
        long resultado = await AyudasMigracionesTest.EscalarAsync(
            motor,
            AyudasMigracionesTest.CadenaConexion(motor),
            """
            SELECT COUNT(*)
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_SCHEMA = @esquema
              AND TABLE_NAME = @tabla
            """,
            ("esquema", esquema),
            ("tabla", tabla));
        return resultado != 0;
    }

    private static Task EjecutarAsync(
        MotorBaseDatosMigracion motor,
        string esquema,
        string sql,
        params (string Nombre, object Valor)[] parametros)
    {
        return EjecutarConParametrosAsync(
            motor,
            AyudasMigracionesTest.CadenaConexion(motor),
            sql,
            parametros);
    }

    private static async Task EjecutarConParametrosAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string sql,
        params (string Nombre, object Valor)[] parametros)
    {
        await using DbConnection conexion = motor == MotorBaseDatosMigracion.PostgreSql
            ? new Npgsql.NpgsqlConnection(cadena)
            : new Microsoft.Data.SqlClient.SqlConnection(cadena);
        await conexion.OpenAsync();
        await using DbCommand comando = conexion.CreateCommand();
        comando.CommandText = sql;

        foreach ((string nombre, object valor) in parametros)
        {
            DbParameter parametro = comando.CreateParameter();
            parametro.ParameterName = nombre;
            parametro.Value = valor;
            comando.Parameters.Add(parametro);
        }

        await comando.ExecuteNonQueryAsync();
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
