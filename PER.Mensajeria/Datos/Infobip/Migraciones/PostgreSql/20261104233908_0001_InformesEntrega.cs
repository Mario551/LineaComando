using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PER.Mensajeria.Datos.Infobip.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0001_InformesEntrega : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "per_informes_entrega_infobip",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    message_id_infobip = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    id_intento_envio_mensaje_infobip = table.Column<long>(type: "bigint", nullable: true),
                    id_estado_infobip = table.Column<int>(type: "integer", nullable: false),
                    estado_infobip = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    id_grupo_estado_infobip = table.Column<int>(type: "integer", nullable: false),
                    grupo_estado_infobip = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    descripcion_estado_infobip = table.Column<string>(type: "text", nullable: true),
                    id_error_infobip = table.Column<int>(type: "integer", nullable: true),
                    error_infobip = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    descripcion_error_infobip = table.Column<string>(type: "text", nullable: true),
                    grupo_error_infobip = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    error_permanente = table.Column<bool>(type: "boolean", nullable: true),
                    enviado_en = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    finalizado_en = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    callback_data = table.Column<string>(type: "text", nullable: true),
                    destinatario = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    canal = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    fecha_recepcion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_informes_entrega_infobip", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_informes_entrega_infobip_intento",
                        column: x => x.id_intento_envio_mensaje_infobip,
                        principalTable: "per_intentos_envio_mensaje_infobip",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_per_informes_entrega_infobip_id_intento_envio_mensaje_infob~",
                table: "per_informes_entrega_infobip",
                column: "id_intento_envio_mensaje_infobip");

            migrationBuilder.CreateIndex(
                name: "per_ix_informes_entrega_infobip_message",
                table: "per_informes_entrega_infobip",
                column: "message_id_infobip");

            migrationBuilder.CreateIndex(
                name: "per_uk_informes_entrega_infobip_message_estado",
                table: "per_informes_entrega_infobip",
                columns: new[] { "message_id_infobip", "id_estado_infobip" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "per_informes_entrega_infobip");
        }
    }
}
