using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PER.Mensajeria.Datos.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0008_VentanaWhatsApp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "per_estados_envio_mensaje",
                columns: new[] { "id", "descripcion" },
                values: new object[] { "bloqueado_ventana", "Bloqueado por la ventana de 24 h" });

            migrationBuilder.InsertData(
                table: "per_tipos_notificacion_administrador",
                columns: new[] { "id", "descripcion" },
                values: new object[] { "envio_bloqueado_ventana", "Envío bloqueado por la ventana de 24 h" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "per_estados_envio_mensaje",
                keyColumn: "id",
                keyValue: "bloqueado_ventana");

            migrationBuilder.DeleteData(
                table: "per_tipos_notificacion_administrador",
                keyColumn: "id",
                keyValue: "envio_bloqueado_ventana");
        }
    }
}
