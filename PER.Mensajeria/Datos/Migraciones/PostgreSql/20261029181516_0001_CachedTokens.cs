using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PER.Mensajeria.Datos.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0001_CachedTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "cached_tokens",
                table: "per_informacion_tecnica_llamadas_ia_linea_conversacion",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "cached_tokens",
                table: "per_informacion_tecnica_llamadas_ia_linea_conversacion");
        }
    }
}
