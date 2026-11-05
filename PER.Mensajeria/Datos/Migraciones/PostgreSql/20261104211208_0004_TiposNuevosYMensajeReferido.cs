using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PER.Mensajeria.Datos.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0004_TiposNuevosYMensajeReferido : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "id_mensaje_referido",
                table: "per_mensajes",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "identificador_externo_mensaje_referido",
                table: "per_mensajes",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "per_autenticaciones_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    estado = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    hash_passkey = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_autenticaciones_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_autenticaciones_mensaje_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_campos_formulario_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    ruta = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    valor = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_campos_formulario_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_campos_formulario_mensaje_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_confirmaciones_pago_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    referencia = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    identificador_pago = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    estado = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    importe = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    identificador_transaccion = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    tipo_transaccion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_confirmaciones_pago_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_confirmaciones_pago_mensaje_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_contactos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    nombre_formateado = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    nombres = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    apellidos = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    organizacion = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    departamento = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    cargo = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    fecha_nacimiento = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_contactos", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_contactos_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_pedidos_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    identificador_catalogo = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_pedidos_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_pedidos_mensaje_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_permisos_llamada_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    respuesta = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    fecha_expiracion = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_permisos_llamada_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_permisos_llamada_mensaje_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_respuestas_interactivas_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    identificador_opcion = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    titulo_opcion = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    descripcion_opcion = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_respuestas_interactivas_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_respuestas_interactivas_mensaje_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_tipos_dato_contacto",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_tipos_dato_contacto", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_direcciones_contactos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_contacto = table.Column<long>(type: "bigint", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    etiqueta = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    calle = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    ciudad = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    departamento_estado = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    codigo_postal = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    pais = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    codigo_pais = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_direcciones_contactos", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_direcciones_contactos_contacto",
                        column: x => x.id_contacto,
                        principalTable: "per_contactos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_productos_pedido_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_pedido_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    identificador_producto = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    cantidad = table.Column<int>(type: "integer", nullable: false),
                    precio_unitario = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_productos_pedido_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_productos_pedido_mensaje_pedido",
                        column: x => x.id_pedido_mensaje,
                        principalTable: "per_pedidos_mensaje",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_datos_contactos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_contacto = table.Column<long>(type: "bigint", nullable: false),
                    id_tipo_dato_contacto = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    etiqueta = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    valor = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    identificador_whatsapp = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_datos_contactos", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_datos_contactos_contacto",
                        column: x => x.id_contacto,
                        principalTable: "per_contactos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "per_fk_datos_contactos_tipo_dato_contacto",
                        column: x => x.id_tipo_dato_contacto,
                        principalTable: "per_tipos_dato_contacto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "per_estados_envio_mensaje",
                columns: new[] { "id", "descripcion" },
                values: new object[] { "no_entregado", "No entregado" });

            migrationBuilder.InsertData(
                table: "per_tipos_dato_contacto",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "email", "Email" },
                    { "telefono", "Telefono" },
                    { "url", "Url" }
                });

            migrationBuilder.InsertData(
                table: "per_tipos_mensaje",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "autenticacion", "Autenticación" },
                    { "confirmacion_pago", "Confirmación de pago" },
                    { "contacto", "Contacto" },
                    { "formulario", "Formulario" },
                    { "pedido", "Pedido" },
                    { "permiso_llamada", "Permiso de llamada" },
                    { "reaccion", "Reacción" },
                    { "respuesta_interactiva", "Respuesta interactiva" },
                    { "sticker", "Sticker" }
                });

            migrationBuilder.InsertData(
                table: "per_tipos_notificacion_administrador",
                columns: new[] { "id", "descripcion" },
                values: new object[] { "mensaje_no_entregado", "Mensaje no entregado" });

            migrationBuilder.CreateIndex(
                name: "per_ix_mensajes_id_mensaje_referido",
                table: "per_mensajes",
                column: "id_mensaje_referido");

            migrationBuilder.CreateIndex(
                name: "per_uk_autenticaciones_mensaje_mensaje",
                table: "per_autenticaciones_mensaje",
                column: "id_mensaje",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_campos_formulario_mensaje_mensaje_orden",
                table: "per_campos_formulario_mensaje",
                columns: new[] { "id_mensaje", "orden" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_confirmaciones_pago_mensaje_mensaje",
                table: "per_confirmaciones_pago_mensaje",
                column: "id_mensaje",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_contactos_mensaje_orden",
                table: "per_contactos",
                columns: new[] { "id_mensaje", "orden" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_datos_contactos_contacto_tipo_orden",
                table: "per_datos_contactos",
                columns: new[] { "id_contacto", "id_tipo_dato_contacto", "orden" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_ix_direcciones_contactos_contacto_orden",
                table: "per_direcciones_contactos",
                columns: new[] { "id_contacto", "orden" });

            migrationBuilder.CreateIndex(
                name: "per_uk_pedidos_mensaje_mensaje",
                table: "per_pedidos_mensaje",
                column: "id_mensaje",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_permisos_llamada_mensaje_mensaje",
                table: "per_permisos_llamada_mensaje",
                column: "id_mensaje",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_ix_productos_pedido_mensaje_pedido_orden",
                table: "per_productos_pedido_mensaje",
                columns: new[] { "id_pedido_mensaje", "orden" });

            migrationBuilder.CreateIndex(
                name: "per_uk_respuestas_interactivas_mensaje_mensaje",
                table: "per_respuestas_interactivas_mensaje",
                column: "id_mensaje",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "per_fk_mensajes_mensaje_referido",
                table: "per_mensajes",
                column: "id_mensaje_referido",
                principalTable: "per_mensajes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "per_fk_mensajes_mensaje_referido",
                table: "per_mensajes");

            migrationBuilder.DropTable(
                name: "per_autenticaciones_mensaje");

            migrationBuilder.DropTable(
                name: "per_campos_formulario_mensaje");

            migrationBuilder.DropTable(
                name: "per_confirmaciones_pago_mensaje");

            migrationBuilder.DropTable(
                name: "per_datos_contactos");

            migrationBuilder.DropTable(
                name: "per_direcciones_contactos");

            migrationBuilder.DropTable(
                name: "per_permisos_llamada_mensaje");

            migrationBuilder.DropTable(
                name: "per_productos_pedido_mensaje");

            migrationBuilder.DropTable(
                name: "per_respuestas_interactivas_mensaje");

            migrationBuilder.DropTable(
                name: "per_tipos_dato_contacto");

            migrationBuilder.DropTable(
                name: "per_contactos");

            migrationBuilder.DropTable(
                name: "per_pedidos_mensaje");

            migrationBuilder.DropIndex(
                name: "per_ix_mensajes_id_mensaje_referido",
                table: "per_mensajes");

            migrationBuilder.DeleteData(
                table: "per_estados_envio_mensaje",
                keyColumn: "id",
                keyValue: "no_entregado");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "autenticacion");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "confirmacion_pago");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "contacto");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "formulario");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "pedido");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "permiso_llamada");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "reaccion");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "respuesta_interactiva");

            migrationBuilder.DeleteData(
                table: "per_tipos_mensaje",
                keyColumn: "id",
                keyValue: "sticker");

            migrationBuilder.DeleteData(
                table: "per_tipos_notificacion_administrador",
                keyColumn: "id",
                keyValue: "mensaje_no_entregado");

            migrationBuilder.DropColumn(
                name: "id_mensaje_referido",
                table: "per_mensajes");

            migrationBuilder.DropColumn(
                name: "identificador_externo_mensaje_referido",
                table: "per_mensajes");
        }
    }
}
