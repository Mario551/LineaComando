using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PER.Mensajeria.Datos.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0009_ElementosMultimediaContexto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "per_elementos_multimedia_contexto",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_metadata_entrada_contexto_ia = table.Column<long>(type: "bigint", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    identificador = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    tipo_mensaje = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    mime = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    extension = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    proveedor = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    clave = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    nombre_archivo = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    tamano_bytes = table.Column<long>(type: "bigint", nullable: true),
                    pie = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    vigente_hasta = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_elementos_multimedia_contexto", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_elementos_multimedia_contexto_metadata_entrada",
                        column: x => x.id_metadata_entrada_contexto_ia,
                        principalTable: "per_metadata_entradas_contexto_ia",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "per_ix_elementos_multimedia_contexto_entrada_orden",
                table: "per_elementos_multimedia_contexto",
                columns: new[] { "id_metadata_entrada_contexto_ia", "orden" });

            migrationBuilder.CreateIndex(
                name: "per_uk_elementos_multimedia_contexto_entrada_identificador",
                table: "per_elementos_multimedia_contexto",
                columns: new[] { "id_metadata_entrada_contexto_ia", "identificador" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "per_elementos_multimedia_contexto");
        }
    }
}
