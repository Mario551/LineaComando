using System.Data.Common;
using Comun;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba la migracion 0004: modelo de los tipos de mensaje nuevos, del mensaje
/// referido, de los catalogos añadidos y de las tablas de contacto y derivadas.
/// </summary>
public class Migracion0004TiposNuevosYMensajeReferidoTest
{
    private static readonly string[] TablasNuevas =
    [
        "per_contactos",
        "per_datos_contactos",
        "per_direcciones_contactos",
        "per_respuestas_interactivas_mensaje",
        "per_campos_formulario_mensaje",
        "per_pedidos_mensaje",
        "per_productos_pedido_mensaje",
        "per_confirmaciones_pago_mensaje",
        "per_permisos_llamada_mensaje",
        "per_autenticaciones_mensaje",
        "per_tipos_dato_contacto"
    ];

    private static readonly string[] TiposMensajeNuevos =
    [
        "contacto",
        "reaccion",
        "respuesta_interactiva",
        "formulario",
        "sticker",
        "pedido",
        "confirmacion_pago",
        "permiso_llamada",
        "autenticacion"
    ];

    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0004_SobreBase0003ConMensajes_DebeCrearTablasYReferidoNulo(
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
                "0003_NoSoportadoYNotificaciones");

            long idLinea = await CrearLineaAsync(motor, cadena, esquema);
            long idMensaje1 = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "primero");
            long idMensaje2 = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "segundo");

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                "0004_TiposNuevosYMensajeReferido");

            foreach (string tabla in TablasNuevas)
            {
                Assert.True(
                    await TablaExisteAsync(motor, esquema, tabla),
                    $"No se creo la tabla {tabla}.");
            }

            Assert.Equal(
                2,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_mensajes")} "
                        + "WHERE id IN (@id1, @id2) "
                        + "AND id_mensaje_referido IS NULL "
                        + "AND identificador_externo_mensaje_referido IS NULL",
                    ("id1", idMensaje1),
                    ("id2", idMensaje2)));

            foreach (string tipo in TiposMensajeNuevos)
            {
                Assert.Equal(
                    1,
                    await AyudasMigracionesTest.EscalarAsync(
                        motor,
                        cadena,
                        $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_mensaje")} "
                            + "WHERE id = @id",
                        ("id", tipo)));
            }

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_estados_envio_mensaje")} "
                        + "WHERE id = @id",
                    ("id", "no_entregado")));

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_notificacion_administrador")} "
                        + "WHERE id = @id",
                    ("id", "mensaje_no_entregado")));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0004_MensajeReferido_DebeAdmitirAutorreferencia(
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

            await EjecutarAsync(
                motor,
                esquema,
                $"UPDATE {AyudasMigracionesTest.Calificado(motor, esquema, "per_mensajes")} "
                    + "SET id_mensaje_referido = @referido WHERE id = @id;",
                ("referido", idMensaje2),
                ("id", idMensaje1));

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_mensajes")} "
                        + "WHERE id = @id AND id_mensaje_referido = @referido",
                    ("id", idMensaje1),
                    ("referido", idMensaje2)));

            await Assert.ThrowsAnyAsync<DbException>(() => EjecutarAsync(
                motor,
                esquema,
                $"UPDATE {AyudasMigracionesTest.Calificado(motor, esquema, "per_mensajes")} "
                    + "SET id_mensaje_referido = @referido WHERE id = @id;",
                ("referido", idMensaje2 + 100000),
                ("id", idMensaje1)));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0004_Contacto_DebeGuardarDatosYDirecciones(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            long idLinea = await MigrarYCrearLineaAsync(motor, cadena, esquema);
            long idMensaje = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "contacto");

            long idContacto = await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_contactos"),
                "id_mensaje, orden, nombre_formateado, nombres, apellidos",
                "@idMensaje, 1, 'Ana Perez', 'Ana', 'Perez'",
                ("idMensaje", idMensaje));

            await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_datos_contactos"),
                "id_contacto, id_tipo_dato_contacto, orden, valor, identificador_whatsapp",
                "@idContacto, 'telefono', 1, '+34600000000', 'wa-123'",
                ("idContacto", idContacto));

            await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_datos_contactos"),
                "id_contacto, id_tipo_dato_contacto, orden, valor",
                "@idContacto, 'email', 2, 'ana@example.test'",
                ("idContacto", idContacto));

            await InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_direcciones_contactos"),
                "id_contacto, orden, etiqueta, calle, ciudad, departamento_estado, "
                    + "codigo_postal, pais, codigo_pais",
                "@idContacto, 1, 'casa', 'Calle Mayor 1', 'Madrid', 'Madrid', '28001', 'España', 'ES'",
                ("idContacto", idContacto));

            Assert.Equal(
                2,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_datos_contactos")} "
                        + "WHERE id_contacto = @id",
                    ("id", idContacto)));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_direcciones_contactos")} "
                        + "WHERE id_contacto = @id",
                    ("id", idContacto)));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_datos_contactos")} "
                        + "WHERE id_contacto = @id AND id_tipo_dato_contacto = @tipo "
                        + "AND identificador_whatsapp = @identificador",
                    ("id", idContacto),
                    ("tipo", "telefono"),
                    ("identificador", "wa-123")));

            await EjecutarAsync(
                motor,
                esquema,
                $"DELETE FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_mensajes")} "
                    + "WHERE id = @id;",
                ("id", idMensaje));

            Assert.Equal(
                0,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_contactos")} "
                        + "WHERE id = @id",
                    ("id", idContacto)));
            Assert.Equal(
                0,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_datos_contactos")} "
                        + "WHERE id_contacto = @id",
                    ("id", idContacto)));
            Assert.Equal(
                0,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_direcciones_contactos")} "
                        + "WHERE id_contacto = @id",
                    ("id", idContacto)));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0004_Down_DebeVolverA0003(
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

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                "0003_NoSoportadoYNotificaciones");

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
                    "per_mensajes",
                    "id_mensaje_referido"));
            Assert.False(
                await MigracionesPrueba.ColumnaExisteAsync(
                    motor,
                    esquema,
                    "per_mensajes",
                    "identificador_externo_mensaje_referido"));

            Assert.Equal(
                0,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_mensaje")} "
                        + "WHERE id IN (@tipo1, @tipo2, @tipo3, @tipo4, @tipo5, @tipo6, @tipo7, @tipo8, @tipo9)",
                    ("tipo1", "contacto"),
                    ("tipo2", "reaccion"),
                    ("tipo3", "respuesta_interactiva"),
                    ("tipo4", "formulario"),
                    ("tipo5", "sticker"),
                    ("tipo6", "pedido"),
                    ("tipo7", "confirmacion_pago"),
                    ("tipo8", "permiso_llamada"),
                    ("tipo9", "autenticacion")));
            Assert.Equal(
                0,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_estados_envio_mensaje")} "
                        + "WHERE id = @id",
                    ("id", "no_entregado")));
            Assert.Equal(
                0,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_notificacion_administrador")} "
                        + "WHERE id = @id",
                    ("id", "mensaje_no_entregado")));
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
            "0004_TiposNuevosYMensajeReferido");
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
            "1, 'prueba_0004', 'Cuenta de prueba', @activa",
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
            "@idLinea, 'texto', 'entrada', @contenido, @fecha, @fecha",
            ("idLinea", idLinea),
            ("contenido", contenido),
            ("fecha", DateTime.UtcNow));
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
