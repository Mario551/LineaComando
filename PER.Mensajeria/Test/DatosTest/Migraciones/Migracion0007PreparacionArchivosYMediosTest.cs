using System.Data.Common;
using Comun;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba la migracion 0007: el estado de preparacion de los archivos, los datos de
/// la descarga desde el canal y el enlace de las entradas de contexto con el archivo.
/// </summary>
public class Migracion0007PreparacionArchivosYMediosTest
{
    private const string Migracion0006 = "0006_MensajesInteractivosSalientes";
    private const string Migracion0007 = "0007_PreparacionArchivosYMedios";

    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0007_SobreBase0006ConArchivos_DebeMarcarNoRequerido(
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
                Migracion0006);

            long idLinea = await CrearLineaAsync(motor, cadena, esquema);
            long idMensaje = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "con archivo");
            long idArchivo = await InsertarArchivoAsync(motor, cadena, esquema, idMensaje);

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                Migracion0007);

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_archivos_mensaje")} "
                        + "WHERE id = @id "
                        + "AND id_estado_preparacion_archivo = 'no_requerido' "
                        + "AND intentos_preparacion = 0 "
                        + "AND ubicacion_origen IS NULL "
                        + "AND error_preparacion IS NULL "
                        + "AND fecha_preparacion IS NULL",
                    ("id", idArchivo)));

            Assert.Equal(
                5,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_estados_preparacion_archivo")}"));

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_estados_preparacion_archivo")} "
                        + "WHERE id = 'no_requerido' AND descripcion = 'No requerido'"));

            Assert.Equal(
                2,
                await ContarFilasNuevasDeTiposEntradaAsync(motor, cadena, esquema));
            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_notificacion_administrador")} "
                        + "WHERE id = 'envio_multimedia_fallido' AND descripcion = 'Envío multimedia fallido'"));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0007_EntradaConArchivo_DebeGuardarse(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            long idLinea = await MigrarYCrearLineaAsync(motor, cadena, esquema);
            long idMensaje = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "con archivo");
            long idArchivo = await InsertarArchivoAsync(motor, cadena, esquema, idMensaje);

            long idEntrada = await InsertarEntradaAsync(motor, cadena, esquema, idLinea, idArchivo);

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_metadata_entradas_contexto_ia")} "
                        + "WHERE id = @id AND id_archivo_mensaje = @idArchivo",
                    ("id", idEntrada),
                    ("idArchivo", idArchivo)));

            await Assert.ThrowsAnyAsync<DbException>(() =>
                InsertarEntradaAsync(motor, cadena, esquema, idLinea, idArchivo + 100000));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0007_EstadoInexistente_DebeFallar(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            long idLinea = await MigrarYCrearLineaAsync(motor, cadena, esquema);
            long idMensaje = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "estado raro");

            await Assert.ThrowsAnyAsync<DbException>(() => InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_archivos_mensaje"),
                "id_mensaje, id_tipo_contenido_archivo, ubicacion_archivo, "
                    + "proveedor_almacenamiento, id_estado_preparacion_archivo",
                "@idMensaje, 'image/jpeg', 'https://origen/archivo', 'ninguno', 'inventado'",
                ("idMensaje", idMensaje)));
        });
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Migracion0007_Down_DebeVolverA0006(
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

            long idLinea = await CrearLineaAsync(motor, cadena, esquema);
            long idMensaje = await InsertarMensajeAsync(motor, cadena, esquema, idLinea, "con archivo");
            long idArchivo = await InsertarArchivoAsync(
                motor,
                cadena,
                esquema,
                idMensaje,
                "pendiente");

            Assert.NotEqual(0, idArchivo);

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Mensajeria,
                Migracion0006);

            Assert.False(
                await TablaExisteAsync(motor, esquema, "per_estados_preparacion_archivo"),
                "La tabla per_estados_preparacion_archivo deberia haberse eliminado.");

            foreach (string columna in new[]
            {
                "id_estado_preparacion_archivo",
                "ubicacion_origen",
                "intentos_preparacion",
                "error_preparacion",
                "fecha_preparacion"
            })
            {
                Assert.False(
                    await MigracionesPrueba.ColumnaExisteAsync(
                        motor,
                        esquema,
                        "per_archivos_mensaje",
                        columna),
                    $"La columna {columna} deberia haberse eliminado.");
            }

            Assert.False(
                await MigracionesPrueba.ColumnaExisteAsync(
                    motor,
                    esquema,
                    "per_metadata_entradas_contexto_ia",
                    "id_archivo_mensaje"));

            Assert.Equal(
                0,
                await ContarFilasNuevasDeTiposEntradaAsync(motor, cadena, esquema));
            Assert.Equal(
                0,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_notificacion_administrador")} "
                        + "WHERE id = 'envio_multimedia_fallido'"));

            Assert.Equal(
                1,
                await AyudasMigracionesTest.EscalarAsync(
                    motor,
                    cadena,
                    $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_archivos_mensaje")} "
                        + "WHERE id = @id",
                    ("id", idArchivo)));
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
            Migracion0007);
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
            "1, 'prueba_0007', 'Cuenta de prueba', @activa",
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
            "@idLinea, 'imagen', 'entrada', @contenido, @fecha, @fecha",
            ("idLinea", idLinea),
            ("contenido", contenido),
            ("fecha", DateTime.UtcNow));
    }

    private static Task<long> InsertarArchivoAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        long idMensaje,
        string? idEstadoPreparacion = null)
    {
        if (idEstadoPreparacion is null)
        {
            return InsertarYObtenerIdAsync(
                motor,
                cadena,
                AyudasMigracionesTest.Calificado(motor, esquema, "per_archivos_mensaje"),
                "id_mensaje, id_tipo_contenido_archivo, ubicacion_archivo, proveedor_almacenamiento",
                "@idMensaje, 'image/jpeg', 'https://origen/archivo', 'ninguno'",
                ("idMensaje", idMensaje));
        }

        return InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_archivos_mensaje"),
            "id_mensaje, id_tipo_contenido_archivo, ubicacion_archivo, "
                + "proveedor_almacenamiento, id_estado_preparacion_archivo",
            "@idMensaje, 'image/jpeg', 'https://origen/archivo', 'ninguno', @estado",
            ("idMensaje", idMensaje),
            ("estado", idEstadoPreparacion));
    }

    private static Task<long> InsertarEntradaAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        long idLinea,
        long idArchivo)
    {
        return InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_metadata_entradas_contexto_ia"),
            "id_linea_conversacion, orden, id_rol_contexto_ia, id_tipo_entrada_contexto_ia, "
                + "fecha_entrada, id_archivo_mensaje",
            "@idLinea, 1, 'user', 'mensaje_entrada', @fecha, @idArchivo",
            ("idLinea", idLinea),
            ("fecha", DateTime.UtcNow),
            ("idArchivo", idArchivo));
    }

    private static Task<long> ContarFilasNuevasDeTiposEntradaAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        return AyudasMigracionesTest.EscalarAsync(
            motor,
            cadena,
            $"SELECT COUNT(*) FROM {AyudasMigracionesTest.Calificado(motor, esquema, "per_tipos_entrada_contexto_ia")} "
                + "WHERE id IN ('decision_ver_archivo', 'resultado_ver_archivo')");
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
