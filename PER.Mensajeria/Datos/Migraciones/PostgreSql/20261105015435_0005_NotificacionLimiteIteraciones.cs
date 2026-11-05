using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PER.Mensajeria.Datos.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0005_NotificacionLimiteIteraciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "per_tipos_notificacion_administrador",
                columns: new[] { "id", "descripcion" },
                values: new object[] { "limite_iteraciones_alcanzado", "Límite de iteraciones alcanzado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "per_tipos_notificacion_administrador",
                keyColumn: "id",
                keyValue: "limite_iteraciones_alcanzado");
        }
    }
}
