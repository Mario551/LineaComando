using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PER.Mensajeria.Datos.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0006_MensajesInteractivosSalientes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "id_opcion_mensaje",
                table: "per_respuestas_interactivas_mensaje",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "per_mensajes_interactivos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    encabezado = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    pie = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    texto_boton = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_mensajes_interactivos", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_mensajes_interactivos_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_opciones_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    seccion = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    identificador = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    titulo = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(72)", maxLength: 72, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_opciones_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_opciones_mensaje_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "per_tipos_entrada_contexto_ia",
                columns: new[] { "id", "descripcion" },
                values: new object[] { "resultado_validacion_salida", "Resultado de validación de salida" });

            migrationBuilder.InsertData(
                table: "per_tipos_mensaje",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "botones", "Botones" },
                    { "lista", "Lista" }
                });

            migrationBuilder.CreateIndex(
                name: "per_ix_respuestas_interactivas_mensaje_id_opcion_mensaje",
                table: "per_respuestas_interactivas_mensaje",
                column: "id_opcion_mensaje");

            migrationBuilder.CreateIndex(
                name: "per_uk_mensajes_interactivos_mensaje",
                table: "per_mensajes_interactivos",
                column: "id_mensaje",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_ix_opciones_mensaje_mensaje_orden",
                table: "per_opciones_mensaje",
                columns: new[] { "id_mensaje", "orden" });

            migrationBuilder.CreateIndex(
                name: "per_uk_opciones_mensaje_mensaje_identificador",
                table: "per_opciones_mensaje",
                columns: new[] { "id_mensaje", "identificador" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "per_fk_respuestas_interactivas_mensaje_opcion_mensaje",
                table: "per_respuestas_interactivas_mensaje",
                column: "id_opcion_mensaje",
                principalTable: "per_opciones_mensaje",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "per_fk_respuestas_interactivas_mensaje_opcion_mensaje",
                table: "per_respuestas_interactivas_mensaje");

            migrationBuilder.DropTable(
                name: "per_mensajes_interactivos");

            migrationBuilder.DropTable(
                name: "per_opciones_mensaje");

            migrationBuilder.DropIndex(
                name: "per_ix_respuestas_interactivas_mensaje_id_opcion_mensaje",
                table: "per_respuestas_interactivas_mensaje");

            migrationBuilder.DeleteData(
                table: "per_tipos_entrada_contexto_ia",
                keyColumn: "id",
                keyValue: "resultado_validacion_salida");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "botones");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "lista");

            migrationBuilder.DropColumn(
                name: "id_opcion_mensaje",
                table: "per_respuestas_interactivas_mensaje");
        }
    }
}
