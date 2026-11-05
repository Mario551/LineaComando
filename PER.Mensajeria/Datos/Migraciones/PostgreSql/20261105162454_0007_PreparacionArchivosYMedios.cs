using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PER.Mensajeria.Datos.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0007_PreparacionArchivosYMedios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "id_archivo_mensaje",
                table: "per_metadata_entradas_contexto_ia",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "error_preparacion",
                table: "per_archivos_mensaje",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "fecha_preparacion",
                table: "per_archivos_mensaje",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "id_estado_preparacion_archivo",
                table: "per_archivos_mensaje",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "no_requerido");

            migrationBuilder.AddColumn<int>(
                name: "intentos_preparacion",
                table: "per_archivos_mensaje",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ubicacion_origen",
                table: "per_archivos_mensaje",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "per_estados_preparacion_archivo",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_estados_preparacion_archivo", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "per_estados_preparacion_archivo",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "en_memoria", "Descargado solo en memoria" },
                    { "fallido", "Fallido" },
                    { "no_requerido", "No requerido" },
                    { "pendiente", "Pendiente" },
                    { "preparado", "Preparado y almacenado" }
                });

            migrationBuilder.InsertData(
                table: "per_tipos_entrada_contexto_ia",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "decision_ver_archivo", "Decisión de ver archivo" },
                    { "resultado_ver_archivo", "Resultado de ver archivo" }
                });

            migrationBuilder.InsertData(
                table: "per_tipos_notificacion_administrador",
                columns: new[] { "id", "descripcion" },
                values: new object[] { "envio_multimedia_fallido", "Envío multimedia fallido" });

            migrationBuilder.CreateIndex(
                name: "per_ix_metadata_entradas_ia_archivo_mensaje",
                table: "per_metadata_entradas_contexto_ia",
                column: "id_archivo_mensaje");

            migrationBuilder.CreateIndex(
                name: "per_ix_archivos_mensaje_estado_preparacion",
                table: "per_archivos_mensaje",
                column: "id_estado_preparacion_archivo");

            migrationBuilder.AddForeignKey(
                name: "per_fk_archivos_mensaje_estado_preparacion",
                table: "per_archivos_mensaje",
                column: "id_estado_preparacion_archivo",
                principalTable: "per_estados_preparacion_archivo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "per_fk_metadata_entradas_contexto_ia_archivo_mensaje",
                table: "per_metadata_entradas_contexto_ia",
                column: "id_archivo_mensaje",
                principalTable: "per_archivos_mensaje",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "per_fk_archivos_mensaje_estado_preparacion",
                table: "per_archivos_mensaje");

            migrationBuilder.DropForeignKey(
                name: "per_fk_metadata_entradas_contexto_ia_archivo_mensaje",
                table: "per_metadata_entradas_contexto_ia");

            migrationBuilder.DropTable(
                name: "per_estados_preparacion_archivo");

            migrationBuilder.DropIndex(
                name: "per_ix_metadata_entradas_ia_archivo_mensaje",
                table: "per_metadata_entradas_contexto_ia");

            migrationBuilder.DropIndex(
                name: "per_ix_archivos_mensaje_estado_preparacion",
                table: "per_archivos_mensaje");

            migrationBuilder.DeleteData(
                table: "per_tipos_entrada_contexto_ia",
                keyColumn: "id",
                keyValue: "decision_ver_archivo");

            migrationBuilder.DeleteData(
                table: "per_tipos_entrada_contexto_ia",
                keyColumn: "id",
                keyValue: "resultado_ver_archivo");

            migrationBuilder.DeleteData(
                table: "per_tipos_notificacion_administrador",
                keyColumn: "id",
                keyValue: "envio_multimedia_fallido");

            migrationBuilder.DropColumn(
                name: "id_archivo_mensaje",
                table: "per_metadata_entradas_contexto_ia");

            migrationBuilder.DropColumn(
                name: "error_preparacion",
                table: "per_archivos_mensaje");

            migrationBuilder.DropColumn(
                name: "fecha_preparacion",
                table: "per_archivos_mensaje");

            migrationBuilder.DropColumn(
                name: "id_estado_preparacion_archivo",
                table: "per_archivos_mensaje");

            migrationBuilder.DropColumn(
                name: "intentos_preparacion",
                table: "per_archivos_mensaje");

            migrationBuilder.DropColumn(
                name: "ubicacion_origen",
                table: "per_archivos_mensaje");
        }
    }
}
