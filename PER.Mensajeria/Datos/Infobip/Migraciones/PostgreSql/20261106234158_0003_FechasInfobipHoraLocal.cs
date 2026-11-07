using Microsoft.EntityFrameworkCore.Migrations;
using PER.Mensajeria.Datos.Migraciones;

#nullable disable

namespace PER.Mensajeria.Datos.Infobip.Migraciones.PostgreSql
{
    /// <inheritdoc />
    /// <remarks>
    /// Convierte a hora local las fechas que Infobip guardo en UTC: los mensajes
    /// entrantes de Infobip, las fechas de sus webhooks y las de los informes de
    /// entrega. La zona es la <see cref="TimeZoneInfo.Local"/> del proceso que
    /// aplica la migracion y la conversion es exacta por fila. Down hace la
    /// conversion inversa.
    /// </remarks>
    public partial class _0003_FechasInfobipHoraLocal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            string zona = LiteralSql(ObtenerIdZona());

            migrationBuilder.Sql($"""
                UPDATE {SqlMigracion.MarcadorEsquema}.per_mensajes AS mensaje
                SET fecha_mensaje = mensaje.fecha_mensaje AT TIME ZONE 'UTC' AT TIME ZONE {zona}
                WHERE mensaje.id_direccion_mensaje = 'entrada'
                  AND (
                      EXISTS (
                          SELECT 1
                          FROM {SqlMigracion.MarcadorEsquema}.per_procesamientos_mensaje_entrante_infobip AS procesamiento
                          WHERE procesamiento.id_mensaje = mensaje.id)
                      OR EXISTS (
                          SELECT 1
                          FROM {SqlMigracion.MarcadorEsquema}.per_webhook_receipts_infobip AS recepcion
                          WHERE recepcion.message_id = mensaje.identificador_externo_mensaje)
                  );
                """);

            migrationBuilder.Sql($"""
                UPDATE {SqlMigracion.MarcadorEsquema}.per_webhook_receipts_infobip
                SET received_at = received_at AT TIME ZONE 'UTC' AT TIME ZONE {zona};
                """);

            migrationBuilder.Sql($"""
                UPDATE {SqlMigracion.MarcadorEsquema}.per_webhook_receipts_infobip
                SET created_at = created_at AT TIME ZONE 'UTC' AT TIME ZONE {zona}
                WHERE created_at IS NOT NULL;
                """);

            migrationBuilder.Sql($"""
                UPDATE {SqlMigracion.MarcadorEsquema}.per_informes_entrega_infobip
                SET enviado_en = enviado_en AT TIME ZONE 'UTC' AT TIME ZONE {zona}
                WHERE enviado_en IS NOT NULL;
                """);

            migrationBuilder.Sql($"""
                UPDATE {SqlMigracion.MarcadorEsquema}.per_informes_entrega_infobip
                SET finalizado_en = finalizado_en AT TIME ZONE 'UTC' AT TIME ZONE {zona}
                WHERE finalizado_en IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            string zona = LiteralSql(ObtenerIdZona());

            migrationBuilder.Sql($"""
                UPDATE {SqlMigracion.MarcadorEsquema}.per_mensajes AS mensaje
                SET fecha_mensaje = mensaje.fecha_mensaje AT TIME ZONE {zona} AT TIME ZONE 'UTC'
                WHERE mensaje.id_direccion_mensaje = 'entrada'
                  AND (
                      EXISTS (
                          SELECT 1
                          FROM {SqlMigracion.MarcadorEsquema}.per_procesamientos_mensaje_entrante_infobip AS procesamiento
                          WHERE procesamiento.id_mensaje = mensaje.id)
                      OR EXISTS (
                          SELECT 1
                          FROM {SqlMigracion.MarcadorEsquema}.per_webhook_receipts_infobip AS recepcion
                          WHERE recepcion.message_id = mensaje.identificador_externo_mensaje)
                  );
                """);

            migrationBuilder.Sql($"""
                UPDATE {SqlMigracion.MarcadorEsquema}.per_webhook_receipts_infobip
                SET received_at = received_at AT TIME ZONE {zona} AT TIME ZONE 'UTC';
                """);

            migrationBuilder.Sql($"""
                UPDATE {SqlMigracion.MarcadorEsquema}.per_webhook_receipts_infobip
                SET created_at = created_at AT TIME ZONE {zona} AT TIME ZONE 'UTC'
                WHERE created_at IS NOT NULL;
                """);

            migrationBuilder.Sql($"""
                UPDATE {SqlMigracion.MarcadorEsquema}.per_informes_entrega_infobip
                SET enviado_en = enviado_en AT TIME ZONE {zona} AT TIME ZONE 'UTC'
                WHERE enviado_en IS NOT NULL;
                """);

            migrationBuilder.Sql($"""
                UPDATE {SqlMigracion.MarcadorEsquema}.per_informes_entrega_infobip
                SET finalizado_en = finalizado_en AT TIME ZONE {zona} AT TIME ZONE 'UTC'
                WHERE finalizado_en IS NOT NULL;
                """);
        }

        private static string LiteralSql(string valor)
        {
            return "'" + valor.Replace("'", "''", StringComparison.Ordinal) + "'";
        }

        private static string ObtenerIdZona()
        {
            string id = TimeZoneInfo.Local.Id;
            return TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out string idIana)
                ? idIana
                : id;
        }
    }
}
