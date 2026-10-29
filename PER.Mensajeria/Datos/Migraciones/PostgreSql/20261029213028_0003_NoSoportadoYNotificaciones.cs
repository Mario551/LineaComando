using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PER.Mensajeria.Datos.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0003_NoSoportadoYNotificaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "per_estados_notificacion_administrador",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_estados_notificacion_administrador", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_tipos_notificacion_administrador",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_tipos_notificacion_administrador", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_notificaciones_administrador",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_tipo_notificacion_administrador = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    id_estado_notificacion_administrador = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    id_conversacion = table.Column<long>(type: "bigint", nullable: true),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: true),
                    resumen = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    intentos = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    ultimo_error = table.Column<string>(type: "text", nullable: true),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP"),
                    fecha_envio = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_notificaciones_administrador", x => x.id);
                    table.ForeignKey(
                        name: "fk_notificaciones_administrador_conversacion",
                        column: x => x.id_conversacion,
                        principalTable: "per_conversaciones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_notificaciones_administrador_estado",
                        column: x => x.id_estado_notificacion_administrador,
                        principalTable: "per_estados_notificacion_administrador",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_notificaciones_administrador_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_notificaciones_administrador_tipo",
                        column: x => x.id_tipo_notificacion_administrador,
                        principalTable: "per_tipos_notificacion_administrador",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_datos_notificacion_administrador",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_notificacion_administrador = table.Column<long>(type: "bigint", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    clave = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    valor = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_datos_notificacion_administrador", x => x.id);
                    table.ForeignKey(
                        name: "fk_datos_notificacion_administrador_notificacion",
                        column: x => x.id_notificacion_administrador,
                        principalTable: "per_notificaciones_administrador",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "per_estados_notificacion_administrador",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "en_proceso", "En proceso" },
                    { "enviada", "Enviada" },
                    { "fallida", "Fallida" },
                    { "pendiente", "Pendiente" }
                });

            migrationBuilder.InsertData(
                table: "per_tipos_mensaje",
                columns: new[] { "id", "descripcion" },
                values: new object[] { "no_soportado", "No soportado" });

            migrationBuilder.InsertData(
                table: "per_tipos_notificacion_administrador",
                columns: new[] { "id", "descripcion" },
                values: new object[] { "mensaje_no_soportado", "Mensaje no soportado" });

            migrationBuilder.CreateIndex(
                name: "ux_datos_notificacion_administrador_clave",
                table: "per_datos_notificacion_administrador",
                columns: new[] { "id_notificacion_administrador", "clave" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_notificaciones_administrador_estado_fecha",
                table: "per_notificaciones_administrador",
                columns: new[] { "id_estado_notificacion_administrador", "fecha_creacion" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "per_datos_notificacion_administrador");

            migrationBuilder.DropTable(
                name: "per_notificaciones_administrador");

            migrationBuilder.DropTable(
                name: "per_estados_notificacion_administrador");

            migrationBuilder.DropTable(
                name: "per_tipos_notificacion_administrador");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "no_soportado");
        }
    }
}
