using System.Data.Common;
using Comun;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Comprueba la migracion 0003 del componente Infobip en los dos motores: convierte
/// a la hora local del proceso las fechas que Infobip guardo en UTC (mensajes
/// entrantes, webhooks e informes de entrega), deja intactos los mensajes salientes,
/// los de otros canales y las fechas de registro, y Down revierte la conversion.
/// </summary>
public class MigracionInfobip0003FechasHoraLocalTest
{
    private static readonly DateTime Utc = new(
        2026,
        1,
        15,
        10,
        0,
        0,
        DateTimeKind.Unspecified);
    private static readonly DateTime LocalRegistro = new(
        2026,
        1,
        15,
        5,
        0,
        0,
        DateTimeKind.Unspecified);

    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task MigracionInfobip0003_DebeConvertirFechasInfobipALocal(
        MotorBaseDatosMigracion motor)
    {
        SaltarSiNoDisponible(motor);
        string cadena = AyudasMigracionesTest.CadenaConexion(motor);
        string esquema = AyudasMigracionesTest.NuevoEsquema();

        await AyudasMigracionesTest.ConEsquemaAsync(motor, esquema, async () =>
        {
            MigradorMensajeria migrador = new();
            await migrador.MigrarAsync(motor, cadena, esquema, incluirInfobip: false);

            string migracionAnterior = motor == MotorBaseDatosMigracion.PostgreSql
                ? "0001_InformesEntrega"
                : "0002_ColumnasReservadasSqlServer";
            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Infobip,
                migracionAnterior);

            long idLineaWhatsApp = await CrearLineaAsync(motor, cadena, esquema, canal: 1);
            long idLineaWeb = await CrearLineaAsync(motor, cadena, esquema, canal: 2);

            long idEntranteConProcesamiento = await InsertarMensajeAsync(
                motor,
                cadena,
                esquema,
                idLineaWhatsApp,
                direccion: "entrada",
                identificadorExterno: "infobip-1");
            long idEntranteAnteriorSinProcesamiento = await InsertarMensajeAsync(
                motor,
                cadena,
                esquema,
                idLineaWhatsApp,
                direccion: "entrada",
                identificadorExterno: "infobip-2");
            long idSaliente = await InsertarMensajeAsync(
                motor,
                cadena,
                esquema,
                idLineaWhatsApp,
                direccion: "salida",
                identificadorExterno: "infobip-1");
            long idOtroCanal = await InsertarMensajeAsync(
                motor,
                cadena,
                esquema,
                idLineaWeb,
                direccion: "entrada",
                identificadorExterno: "otro-canal-1");
            long idAjenoAInfobip = await InsertarMensajeAsync(
                motor,
                cadena,
                esquema,
                idLineaWhatsApp,
                direccion: "entrada",
                identificadorExterno: "desconocido-1");

            long idRecepcionConProcesamiento = await InsertarRecepcionAsync(
                motor,
                cadena,
                esquema,
                "infobip-1");
            long idRecepcionSinProcesamiento = await InsertarRecepcionAsync(
                motor,
                cadena,
                esquema,
                "infobip-2");
            await InsertarProcesamientoAsync(
                motor,
                cadena,
                esquema,
                idRecepcionConProcesamiento,
                idEntranteConProcesamiento);
            long idInforme = await InsertarInformeAsync(motor, cadena, esquema);

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Infobip,
                "0003_FechasInfobipHoraLocal");

            DateTime esperado = ConvertirAHoraLocal(Utc);

            Assert.Equal(
                esperado,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_mensajes",
                    "fecha_mensaje",
                    idEntranteConProcesamiento));
            Assert.Equal(
                esperado,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_mensajes",
                    "fecha_mensaje",
                    idEntranteAnteriorSinProcesamiento));
            Assert.Equal(
                Utc,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_mensajes",
                    "fecha_mensaje",
                    idSaliente));
            Assert.Equal(
                Utc,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_mensajes",
                    "fecha_mensaje",
                    idOtroCanal));
            Assert.Equal(
                Utc,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_mensajes",
                    "fecha_mensaje",
                    idAjenoAInfobip));

            Assert.Equal(
                esperado,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_webhook_receipts_infobip",
                    "received_at",
                    idRecepcionConProcesamiento,
                    "record_id"));
            Assert.Equal(
                esperado,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_webhook_receipts_infobip",
                    "created_at",
                    idRecepcionSinProcesamiento,
                    "record_id"));
            Assert.Equal(
                LocalRegistro,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_webhook_receipts_infobip",
                    "record_created_at",
                    idRecepcionConProcesamiento,
                    "record_id"));

            Assert.Equal(
                esperado,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_informes_entrega_infobip",
                    "enviado_en",
                    idInforme));
            Assert.Equal(
                esperado,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_informes_entrega_infobip",
                    "finalizado_en",
                    idInforme));
            Assert.Equal(
                LocalRegistro,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_informes_entrega_infobip",
                    "fecha_recepcion",
                    idInforme));

            await migrador.MigrarHastaAsync(
                motor,
                cadena,
                esquema,
                ComponenteMigracion.Infobip,
                migracionAnterior);

            Assert.Equal(
                Utc,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_mensajes",
                    "fecha_mensaje",
                    idEntranteConProcesamiento));
            Assert.Equal(
                Utc,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_webhook_receipts_infobip",
                    "received_at",
                    idRecepcionConProcesamiento,
                    "record_id"));
            Assert.Equal(
                Utc,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_webhook_receipts_infobip",
                    "created_at",
                    idRecepcionSinProcesamiento,
                    "record_id"));
            Assert.Equal(
                Utc,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_informes_entrega_infobip",
                    "enviado_en",
                    idInforme));
            Assert.Equal(
                Utc,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_informes_entrega_infobip",
                    "finalizado_en",
                    idInforme));
            Assert.Equal(
                LocalRegistro,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_webhook_receipts_infobip",
                    "record_created_at",
                    idRecepcionConProcesamiento,
                    "record_id"));
            Assert.Equal(
                Utc,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_mensajes",
                    "fecha_mensaje",
                    idSaliente));
            Assert.Equal(
                Utc,
                await LeerFechaAsync(
                    motor,
                    cadena,
                    esquema,
                    "per_mensajes",
                    "fecha_mensaje",
                    idOtroCanal));
        });
    }

    private static DateTime ConvertirAHoraLocal(DateTime utc)
    {
        DateTime convertida = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(utc, DateTimeKind.Utc),
            TimeZoneInfo.Local);
        return DateTime.SpecifyKind(convertida, DateTimeKind.Unspecified);
    }

    private static async Task<long> CrearLineaAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        int canal)
    {
        long idCuenta = await InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_cuentas_canal"),
            ["id_canal_comunicacion", "cuenta", "descripcion", "activa"],
            "@canal, @cuenta, 'Cuenta de prueba', @activa",
            ("canal", canal),
            ("cuenta", $"cuenta_{Guid.NewGuid():N}"),
            ("activa", true));

        // El canal de la conversacion no interviene en la identificacion de Infobip;
        // se crea otro para comprobar que sus mensajes no se tocan.

        long idConversacion = await InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_conversaciones"),
            ["id_cuenta_canal", "fecha_actualizacion"],
            "@idCuenta, @fecha",
            ("idCuenta", idCuenta),
            ("fecha", LocalRegistro));

        return await InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_lineas_conversacion"),
            ["id_conversacion", "fecha_inicio", "fecha_ultima_actividad", "activa"],
            "@idConversacion, @fecha, @fecha, @activa",
            ("idConversacion", idConversacion),
            ("fecha", LocalRegistro),
            ("activa", true));
    }

    private static Task<long> InsertarMensajeAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        long idLinea,
        string direccion,
        string? identificadorExterno)
    {
        return InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_mensajes"),
            [
                "id_linea_conversacion",
                "id_tipo_mensaje",
                "id_direccion_mensaje",
                "identificador_externo_mensaje",
                "fecha_mensaje",
                "fecha_creacion",
                "fecha_actualizacion"
            ],
            "@idLinea, 'texto', @direccion, @identificador, @fecha, @fecha, @fecha",
            ("idLinea", idLinea),
            ("direccion", direccion),
            ("identificador", identificadorExterno!),
            ("fecha", Utc));
    }

    private static Task<long> InsertarRecepcionAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        string messageId)
    {
        return InsertarYObtenerIdConClaveAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_webhook_receipts_infobip"),
            [
                Columna(motor, "from"),
                Columna(motor, "to"),
                "integration_type",
                "received_at",
                "message_id",
                "acknowledged",
                "hash",
                "created_at",
                "record_created_at"
            ],
            "@desde, @hasta, 'WHATSAPP', @recibido, @mensaje, @reconocido, 'hash', @creado, @registro",
            "record_id",
            ("desde", "573000000001"),
            ("hasta", "573000000002"),
            ("recibido", Utc),
            ("mensaje", messageId),
            ("reconocido", true),
            ("creado", Utc),
            ("registro", LocalRegistro));
    }

    private static Task<long> InsertarProcesamientoAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        long idRecepcion,
        long idMensaje)
    {
        return InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(
                motor,
                esquema,
                "per_procesamientos_mensaje_entrante_infobip"),
            ["id_webhook_receipt_infobip", "id_estado", "id_mensaje", "intentos", "fecha_creacion"],
            "@recepcion, 'pendiente', @mensaje, 0, @fecha",
            ("recepcion", idRecepcion),
            ("mensaje", idMensaje),
            ("fecha", LocalRegistro));
    }

    private static Task<long> InsertarInformeAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema)
    {
        return InsertarYObtenerIdAsync(
            motor,
            cadena,
            AyudasMigracionesTest.Calificado(motor, esquema, "per_informes_entrega_infobip"),
            [
                "message_id_infobip",
                "id_estado_infobip",
                "estado_infobip",
                "id_grupo_estado_infobip",
                "grupo_estado_infobip",
                "enviado_en",
                "finalizado_en",
                "destinatario",
                "canal",
                "fecha_recepcion"
            ],
            "@mensaje, 5, 'DELIVERED_TO_HANDSET', 3, 'DELIVERED', @enviado, @finalizado, '573000000002', 'WHATSAPP', @registro",
            ("mensaje", $"informe-{Guid.NewGuid():N}"),
            ("enviado", Utc),
            ("finalizado", Utc),
            ("registro", LocalRegistro));
    }

    private static Task<long> InsertarYObtenerIdAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string tabla,
        string[] columnas,
        string valores,
        params (string Nombre, object Valor)[] parametros)
    {
        return InsertarYObtenerIdConClaveAsync(
            motor,
            cadena,
            tabla,
            columnas,
            valores,
            "id",
            parametros);
    }

    private static async Task<long> InsertarYObtenerIdConClaveAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string tabla,
        string[] columnas,
        string valores,
        string clave,
        params (string Nombre, object Valor)[] parametros)
    {
        string listaColumnas = string.Join(", ", columnas);
        string sql = motor == MotorBaseDatosMigracion.PostgreSql
            ? $"INSERT INTO {tabla} ({listaColumnas}) VALUES ({valores}) RETURNING {clave};"
            : $"INSERT INTO {tabla} ({listaColumnas}) OUTPUT INSERTED.{clave} VALUES ({valores});";

        return await AyudasMigracionesTest.EscalarAsync(motor, cadena, sql, parametros);
    }

    private static string Columna(MotorBaseDatosMigracion motor, string columna)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? $"\"{columna}\""
            : $"[{columna}]";
    }

    private static async Task<DateTime> LeerFechaAsync(
        MotorBaseDatosMigracion motor,
        string cadena,
        string esquema,
        string tabla,
        string columna,
        long id,
        string clave = "id")
    {
        await using DbConnection conexion = motor == MotorBaseDatosMigracion.PostgreSql
            ? new Npgsql.NpgsqlConnection(cadena)
            : new Microsoft.Data.SqlClient.SqlConnection(cadena);
        await conexion.OpenAsync();
        await using DbCommand comando = conexion.CreateCommand();
        comando.CommandText =
            $"SELECT {Columna(motor, columna)} "
            + $"FROM {AyudasMigracionesTest.Calificado(motor, esquema, tabla)} "
            + $"WHERE {Columna(motor, clave)} = @id;";
        DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = "@id";
        parametro.Value = id;
        comando.Parameters.Add(parametro);

        object? resultado = await comando.ExecuteScalarAsync();
        return DateTime.SpecifyKind(
            Convert.ToDateTime(resultado, System.Globalization.CultureInfo.InvariantCulture),
            DateTimeKind.Unspecified);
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
