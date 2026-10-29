using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PER.Mensajeria.Datos.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0002_TiposContenidoArchivo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "per_tipos_contenido_archivo",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "application/msword", "Documento Word" },
                    { "application/octet-stream", "Archivo binario" },
                    { "application/vnd.ms-excel", "Hoja de calculo Excel" },
                    { "application/vnd.ms-powerpoint", "Presentacion PowerPoint" },
                    { "application/vnd.openxmlformats-officedocument.presentationml.presentation", "Presentacion PowerPoint Open XML" },
                    { "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Hoja de calculo Excel Open XML" },
                    { "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "Documento Word Open XML" },
                    { "audio/aac", "Audio AAC" },
                    { "audio/amr", "Audio AMR" },
                    { "audio/mp4", "Audio MP4" },
                    { "audio/opus", "Audio Opus" },
                    { "audio/wav", "Audio WAV" },
                    { "image/gif", "Imagen GIF" },
                    { "image/webp", "Imagen WebP" },
                    { "text/csv", "Valores separados por comas" },
                    { "text/plain", "Texto plano" },
                    { "video/3gpp", "Video 3GPP" },
                    { "video/quicktime", "Video QuickTime" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "application/msword");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "application/octet-stream");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "application/vnd.ms-excel");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "application/vnd.ms-powerpoint");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "application/vnd.openxmlformats-officedocument.presentationml.presentation");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "application/vnd.openxmlformats-officedocument.wordprocessingml.document");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "audio/aac");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "audio/amr");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "audio/mp4");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "audio/opus");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "audio/wav");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "image/gif");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "image/webp");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "text/csv");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "text/plain");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "video/3gpp");

            migrationBuilder.DeleteData(
                table: "per_tipos_contenido_archivo",
                keyColumn: "id",
                keyValue: "video/quicktime");
        }
    }
}
