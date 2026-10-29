using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PER.Mensajeria.Datos.Infobip.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0000_Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "per_estados_intento_envio_mensaje_infobip",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_estados_intento_envio_infobip", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_estados_procesamiento_mensaje_entrante_infobip",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_estados_proc_entrada_infobip", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_message_types_infobip",
                columns: table => new
                {
                    type = table.Column<string>(type: "text", nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_message_types_infobip", x => x.type);
                    table.CheckConstraint("per_ck_message_types_infobip_type_not_empty", "TRIM(type) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "per_webhook_receipts_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    entity_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    application_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    from = table.Column<string>(type: "text", nullable: false),
                    to = table.Column<string>(type: "text", nullable: false),
                    integration_type = table.Column<string>(type: "text", nullable: false),
                    received_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    keyword = table.Column<string>(type: "text", nullable: true),
                    message_id = table.Column<string>(type: "text", nullable: false),
                    paired_message_id = table.Column<string>(type: "text", nullable: true),
                    callback_data = table.Column<string>(type: "text", nullable: true),
                    price_per_message = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    currency = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "text", nullable: true),
                    phone_number = table.Column<string>(type: "text", nullable: true),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    parent_user_id = table.Column<string>(type: "text", nullable: true),
                    username = table.Column<string>(type: "text", nullable: true),
                    acknowledged = table.Column<bool>(type: "boolean", nullable: true),
                    hash = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_webhook_receipts_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_webhook_receipts_infobip_identity_all_or_none", "(acknowledged IS NULL AND hash IS NULL AND created_at IS NULL) OR (acknowledged IS NOT NULL AND hash IS NOT NULL AND created_at IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "per_intentos_envio_mensaje_infobip",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_envio_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    numero_intento = table.Column<int>(type: "integer", nullable: false),
                    id_estado = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    endpoint = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    solicitud_json = table.Column<string>(type: "text", nullable: true),
                    respuesta_json = table.Column<string>(type: "text", nullable: true),
                    status_http = table.Column<int>(type: "integer", nullable: true),
                    message_id_infobip = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    id_grupo_estado_infobip = table.Column<int>(type: "integer", nullable: true),
                    grupo_estado_infobip = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    id_estado_infobip = table.Column<int>(type: "integer", nullable: true),
                    estado_infobip = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    descripcion_estado_infobip = table.Column<string>(type: "text", nullable: true),
                    error = table.Column<string>(type: "text", nullable: true),
                    fecha_inicio = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    fecha_finalizacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_intentos_envio_infobip", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_intento_envio_infobip_envio",
                        column: x => x.id_envio_mensaje,
                        principalTable: "per_envios_mensaje",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "per_fk_intento_envio_infobip_estado",
                        column: x => x.id_estado,
                        principalTable: "per_estados_intento_envio_mensaje_infobip",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_inbound_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_webhook_receipts_infobip = table.Column<long>(type: "bigint", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_inbound_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "per_fk_inbound_messages_infobip_message_types_infobip",
                        column: x => x.type,
                        principalTable: "per_message_types_infobip",
                        principalColumn: "type",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "per_fk_inbound_messages_infobip_webhook_receipts_infobip",
                        column: x => x.record_id_webhook_receipts_infobip,
                        principalTable: "per_webhook_receipts_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_procesamientos_mensaje_entrante_infobip",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_webhook_receipt_infobip = table.Column<long>(type: "bigint", nullable: false),
                    id_estado = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: true),
                    intentos = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    error = table.Column<string>(type: "text", nullable: true),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    fecha_despachado = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    fecha_procesado = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_procesamientos_entrada_infobip", x => x.id);
                    table.ForeignKey(
                        name: "per_fk_proc_entrada_infobip_estado",
                        column: x => x.id_estado,
                        principalTable: "per_estados_procesamiento_mensaje_entrante_infobip",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "per_fk_proc_entrada_infobip_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "per_fk_proc_entrada_infobip_webhook",
                        column: x => x.id_webhook_receipt_infobip,
                        principalTable: "per_webhook_receipts_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_audio_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false),
                    caption = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_audio_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "FK_per_audio_messages_infobip_per_inbound_messages_infobip_rec~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_button_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    text = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    payload = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_button_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "FK_per_button_messages_infobip_per_inbound_messages_infobip_re~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_call_permission_reply_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    response = table.Column<string>(type: "text", nullable: false),
                    expiration_timestamp = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_call_permission_reply_messages_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_call_permission_reply_messages_response", "response IN ('ACCEPT', 'REJECT')");
                    table.ForeignKey(
                        name: "per_fk_call_permission_reply_messages_inbound",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_contact_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_contact_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "per_fk_contact_messages_infobip_inbound_messages_infobip",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_document_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false),
                    caption = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_document_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "FK_per_document_messages_infobip_per_inbound_messages_infobip_~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_flow_reply_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_flow_reply_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "per_fk_flow_reply_messages_inbound",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_image_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false),
                    caption = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_image_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "FK_per_image_messages_infobip_per_inbound_messages_infobip_rec~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_in_thread_authentication_reply_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    business_scoped_passkey_hash = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_in_thread_authentication_reply_messages_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_in_thread_authentication_reply_status", "status IN ('UNSUPPORTED', 'VERIFIED', 'INTERACTION_CANCELED', 'VERIFICATION_FAILED', 'UNKNOWN')");
                    table.ForeignKey(
                        name: "per_fk_in_thread_authentication_reply_inbound",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_infected_content_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    malware = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_infected_content_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "FK_per_infected_content_messages_infobip_per_inbound_messages_~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_interactive_button_reply_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    title = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_interactive_button_reply_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "per_fk_interactive_button_reply_messages_inbound",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_interactive_list_reply_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    title = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    description = table.Column<string>(type: "character varying(72)", maxLength: 72, nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_interactive_list_reply_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "per_fk_interactive_list_reply_messages_inbound",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_location_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
                    address = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "text", nullable: true),
                    url = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_location_messages_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_location_messages_infobip_latitude", "latitude >= -90 AND latitude <= 90");
                    table.CheckConstraint("per_ck_location_messages_infobip_longitude", "longitude >= -180 AND longitude <= 180");
                    table.ForeignKey(
                        name: "FK_per_location_messages_infobip_per_inbound_messages_infobip_~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_message_contexts_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    from = table.Column<string>(type: "text", nullable: true),
                    id = table.Column<string>(type: "text", nullable: true),
                    group_id = table.Column<string>(type: "text", nullable: true),
                    catalog_id = table.Column<string>(type: "text", nullable: true),
                    product_retailer_id = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_message_contexts_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_message_contexts_infobip_referred_product_all_or_none", "(catalog_id IS NULL AND product_retailer_id IS NULL) OR (catalog_id IS NOT NULL AND product_retailer_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "per_fk_message_contexts_infobip_inbound_messages_infobip",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_message_referrals_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    source_type = table.Column<string>(type: "text", nullable: false),
                    source_id = table.Column<string>(type: "text", nullable: true),
                    source_url = table.Column<string>(type: "text", nullable: false),
                    headline = table.Column<string>(type: "text", nullable: true),
                    body = table.Column<string>(type: "text", nullable: true),
                    type = table.Column<string>(type: "text", nullable: true),
                    url = table.Column<string>(type: "text", nullable: true),
                    ctwa_click_id = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_message_referrals_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_message_referrals_infobip_media_all_or_none", "(type IS NULL AND url IS NULL) OR (type IS NOT NULL AND url IS NOT NULL)");
                    table.CheckConstraint("per_ck_message_referrals_infobip_media_type", "type IS NULL OR type IN ('IMAGE', 'VIDEO')");
                    table.CheckConstraint("per_ck_message_referrals_infobip_source_type", "source_type IN ('AD', 'POST', 'UNKNOWN')");
                    table.ForeignKey(
                        name: "per_fk_message_referrals_infobip_inbound_messages_infobip",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_order_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    catalog_id = table.Column<string>(type: "text", nullable: false),
                    text = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_order_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "per_fk_order_messages_inbound",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_payment_confirmation_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    reference_id = table.Column<string>(type: "text", nullable: false),
                    payment_id = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    currency = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<int>(type: "integer", nullable: false),
                    offset = table.Column<int>(type: "integer", nullable: false),
                    transaction_id = table.Column<string>(type: "text", nullable: false),
                    transaction_type = table.Column<string>(type: "text", nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_payment_confirmation_messages_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_payment_confirmation_messages_currency", "currency IN ('INR', 'BRL', 'UNKNOWN')");
                    table.CheckConstraint("per_ck_payment_confirmation_messages_status", "status IN ('PENDING', 'FAILED', 'SUCCESS', 'CANCELED', 'UNKNOWN')");
                    table.CheckConstraint("per_ck_payment_confirmation_messages_transaction_type", "transaction_type IN ('UPI', 'BR', 'UNKNOWN')");
                    table.ForeignKey(
                        name: "per_fk_payment_confirmation_messages_inbound",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_reaction_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    emoji = table.Column<string>(type: "text", nullable: true),
                    action = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_reaction_messages_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_reaction_messages_action", "action IS NULL OR action IN ('ADDED', 'REMOVED')");
                    table.ForeignKey(
                        name: "per_fk_reaction_messages_inbound",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_sticker_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_sticker_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "FK_per_sticker_messages_infobip_per_inbound_messages_infobip_r~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_text_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_text_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "FK_per_text_messages_infobip_per_inbound_messages_infobip_reco~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_unsupported_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_unsupported_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "FK_per_unsupported_messages_infobip_per_inbound_messages_infob~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_video_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false),
                    caption = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_video_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "FK_per_video_messages_infobip_per_inbound_messages_infobip_rec~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_voice_messages_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_inbound_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false),
                    caption = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_voice_messages_infobip", x => x.record_id);
                    table.ForeignKey(
                        name: "FK_per_voice_messages_infobip_per_inbound_messages_infobip_rec~",
                        column: x => x.record_id_inbound_messages_infobip,
                        principalTable: "per_inbound_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_shared_contacts_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_contact_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    contact_index = table.Column<int>(type: "integer", nullable: false),
                    birthday = table.Column<DateOnly>(type: "date", nullable: true),
                    first_name = table.Column<string>(type: "text", nullable: true),
                    last_name = table.Column<string>(type: "text", nullable: true),
                    middle_name = table.Column<string>(type: "text", nullable: true),
                    name_suffix = table.Column<string>(type: "text", nullable: true),
                    name_prefix = table.Column<string>(type: "text", nullable: true),
                    formatted_name = table.Column<string>(type: "text", nullable: true),
                    company = table.Column<string>(type: "text", nullable: true),
                    department = table.Column<string>(type: "text", nullable: true),
                    title = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_shared_contacts_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_shared_contacts_infobip_contact_index", "contact_index >= 0");
                    table.ForeignKey(
                        name: "per_fk_shared_contacts_infobip_contact_messages_infobip",
                        column: x => x.record_id_contact_messages_infobip,
                        principalTable: "per_contact_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_flow_response_nodes_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_flow_reply_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    record_id_flow_response_nodes_infobip_parent = table.Column<long>(type: "bigint", nullable: true),
                    key = table.Column<string>(type: "text", nullable: true),
                    element_index = table.Column<int>(type: "integer", nullable: true),
                    node_type = table.Column<string>(type: "text", nullable: false),
                    text_value = table.Column<string>(type: "text", nullable: true),
                    numeric_value = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    boolean_value = table.Column<bool>(type: "boolean", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_flow_response_nodes_infobip", x => x.record_id);
                    table.UniqueConstraint("per_uk_flow_response_nodes_owner_record", x => new { x.record_id_flow_reply_messages_infobip, x.record_id });
                    table.CheckConstraint("per_ck_flow_response_nodes_element_index", "element_index IS NULL OR element_index >= 0");
                    table.CheckConstraint("per_ck_flow_response_nodes_key_or_index", "((key IS NOT NULL AND element_index IS NULL) OR (key IS NULL AND element_index IS NOT NULL))");
                    table.CheckConstraint("per_ck_flow_response_nodes_node_type", "node_type IN ('OBJECT', 'ARRAY', 'STRING', 'NUMBER', 'BOOLEAN', 'NULL')");
                    table.CheckConstraint("per_ck_flow_response_nodes_root_key", "record_id_flow_response_nodes_infobip_parent IS NOT NULL OR key IS NOT NULL");
                    table.CheckConstraint("per_ck_flow_response_nodes_typed_value", "((node_type IN ('OBJECT', 'ARRAY', 'NULL') AND text_value IS NULL AND numeric_value IS NULL AND boolean_value IS NULL) OR (node_type = 'STRING' AND text_value IS NOT NULL AND numeric_value IS NULL AND boolean_value IS NULL) OR (node_type = 'NUMBER' AND text_value IS NULL AND numeric_value IS NOT NULL AND boolean_value IS NULL) OR (node_type = 'BOOLEAN' AND text_value IS NULL AND numeric_value IS NULL AND boolean_value IS NOT NULL))");
                    table.ForeignKey(
                        name: "per_fk_flow_response_nodes_flow_reply_message",
                        column: x => x.record_id_flow_reply_messages_infobip,
                        principalTable: "per_flow_reply_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "per_fk_flow_response_nodes_parent",
                        columns: x => new { x.record_id_flow_reply_messages_infobip, x.record_id_flow_response_nodes_infobip_parent },
                        principalTable: "per_flow_response_nodes_infobip",
                        principalColumns: new[] { "record_id_flow_reply_messages_infobip", "record_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_order_product_items_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_order_messages_infobip = table.Column<long>(type: "bigint", nullable: false),
                    product_item_index = table.Column<int>(type: "integer", nullable: false),
                    currency = table.Column<string>(type: "text", nullable: false),
                    item_price = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    product_retailer_id = table.Column<string>(type: "text", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_order_product_items_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_order_product_items_product_item_index", "product_item_index >= 0");
                    table.CheckConstraint("per_ck_order_product_items_quantity", "quantity >= 1");
                    table.ForeignKey(
                        name: "per_fk_order_product_items_order_message",
                        column: x => x.record_id_order_messages_infobip,
                        principalTable: "per_order_messages_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_contact_addresses_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_shared_contacts_infobip = table.Column<long>(type: "bigint", nullable: false),
                    address_index = table.Column<int>(type: "integer", nullable: false),
                    street = table.Column<string>(type: "text", nullable: true),
                    city = table.Column<string>(type: "text", nullable: true),
                    state = table.Column<string>(type: "text", nullable: true),
                    zip = table.Column<string>(type: "text", nullable: true),
                    country = table.Column<string>(type: "text", nullable: true),
                    country_code = table.Column<string>(type: "text", nullable: true),
                    type = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_contact_addresses_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_contact_addresses_infobip_address_index", "address_index >= 0");
                    table.ForeignKey(
                        name: "per_fk_contact_addresses_infobip_shared_contacts_infobip",
                        column: x => x.record_id_shared_contacts_infobip,
                        principalTable: "per_shared_contacts_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_contact_emails_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_shared_contacts_infobip = table.Column<long>(type: "bigint", nullable: false),
                    email_index = table.Column<int>(type: "integer", nullable: false),
                    email = table.Column<string>(type: "text", nullable: true),
                    type = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_contact_emails_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_contact_emails_infobip_email_index", "email_index >= 0");
                    table.ForeignKey(
                        name: "per_fk_contact_emails_infobip_shared_contacts_infobip",
                        column: x => x.record_id_shared_contacts_infobip,
                        principalTable: "per_shared_contacts_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_contact_phones_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_shared_contacts_infobip = table.Column<long>(type: "bigint", nullable: false),
                    phone_index = table.Column<int>(type: "integer", nullable: false),
                    phone = table.Column<string>(type: "text", nullable: true),
                    type = table.Column<string>(type: "text", nullable: true),
                    wa_id = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_contact_phones_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_contact_phones_infobip_phone_index", "phone_index >= 0");
                    table.CheckConstraint("per_ck_contact_phones_infobip_type", "type IS NULL OR type IN ('CELL', 'MAIN', 'IPHONE', 'HOME', 'WORK')");
                    table.ForeignKey(
                        name: "per_fk_contact_phones_infobip_shared_contacts_infobip",
                        column: x => x.record_id_shared_contacts_infobip,
                        principalTable: "per_shared_contacts_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "per_contact_urls_infobip",
                columns: table => new
                {
                    record_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    record_id_shared_contacts_infobip = table.Column<long>(type: "bigint", nullable: false),
                    url_index = table.Column<int>(type: "integer", nullable: false),
                    url = table.Column<string>(type: "text", nullable: true),
                    type = table.Column<string>(type: "text", nullable: true),
                    record_created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    record_updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("per_pk_contact_urls_infobip", x => x.record_id);
                    table.CheckConstraint("per_ck_contact_urls_infobip_url_index", "url_index >= 0");
                    table.ForeignKey(
                        name: "per_fk_contact_urls_infobip_shared_contacts_infobip",
                        column: x => x.record_id_shared_contacts_infobip,
                        principalTable: "per_shared_contacts_infobip",
                        principalColumn: "record_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "per_estados_intento_envio_mensaje_infobip",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "aceptado", "Solicitud aceptada por Infobip para procesamiento" },
                    { "enviando", "Solicitud preparada y potencialmente enviada a Infobip" },
                    { "fallido", "Solicitud rechazada o invalida antes de ser aceptada" },
                    { "incierto", "No fue posible determinar si Infobip acepto la solicitud" }
                });

            migrationBuilder.InsertData(
                table: "per_estados_procesamiento_mensaje_entrante_infobip",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "despachado", "Entregado al worker y pendiente de confirmacion" },
                    { "error", "No se pudo convertir o despachar al flujo generico" },
                    { "pendiente", "Pendiente de entregar al flujo generico de mensajeria" },
                    { "procesado", "Relacionado con el mensaje generico persistido" }
                });

            migrationBuilder.InsertData(
                table: "per_message_types_infobip",
                columns: new[] { "type", "record_created_at", "record_updated_at" },
                values: new object[,]
                {
                    { "AUDIO", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "BUTTON", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "CONTACT", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "DOCUMENT", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "IMAGE", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "INFECTED_CONTENT", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "INTERACTIVE_BUTTON_REPLY", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "INTERACTIVE_CALL_PERMISSION_REPLY", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "INTERACTIVE_FLOW_REPLY", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "INTERACTIVE_IN_THREAD_AUTHENTICATION_REPLY", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "INTERACTIVE_LIST_REPLY", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "INTERACTIVE_PAYMENT_CONFIRMATION", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "LOCATION", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "ORDER", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "REACTION", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "STICKER", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "TEXT", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "UNSUPPORTED", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "VIDEO", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null },
                    { "VOICE", new DateTime(2026, 7, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_per_audio_messages_infobip_record_id_inbound_messages_infob~",
                table: "per_audio_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_per_button_messages_infobip_record_id_inbound_messages_info~",
                table: "per_button_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_call_permission_reply_messages_inbound",
                table: "per_call_permission_reply_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_contact_addresses_infobip_parent_index",
                table: "per_contact_addresses_infobip",
                columns: new[] { "record_id_shared_contacts_infobip", "address_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_contact_emails_infobip_parent_index",
                table: "per_contact_emails_infobip",
                columns: new[] { "record_id_shared_contacts_infobip", "email_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_contact_messages_infobip_inbound_message",
                table: "per_contact_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_contact_phones_infobip_parent_index",
                table: "per_contact_phones_infobip",
                columns: new[] { "record_id_shared_contacts_infobip", "phone_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_contact_urls_infobip_parent_index",
                table: "per_contact_urls_infobip",
                columns: new[] { "record_id_shared_contacts_infobip", "url_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_per_document_messages_infobip_record_id_inbound_messages_in~",
                table: "per_document_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_flow_reply_messages_inbound",
                table: "per_flow_reply_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_flow_response_nodes_root_key",
                table: "per_flow_response_nodes_infobip",
                columns: new[] { "record_id_flow_reply_messages_infobip", "key" },
                unique: true,
                filter: "record_id_flow_response_nodes_infobip_parent IS NULL AND key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "per_uk_flow_response_nodes_sibling_index",
                table: "per_flow_response_nodes_infobip",
                columns: new[] { "record_id_flow_reply_messages_infobip", "record_id_flow_response_nodes_infobip_parent", "element_index" },
                unique: true,
                filter: "record_id_flow_response_nodes_infobip_parent IS NOT NULL AND element_index IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "per_uk_flow_response_nodes_sibling_key",
                table: "per_flow_response_nodes_infobip",
                columns: new[] { "record_id_flow_reply_messages_infobip", "record_id_flow_response_nodes_infobip_parent", "key" },
                unique: true,
                filter: "record_id_flow_response_nodes_infobip_parent IS NOT NULL AND key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_per_image_messages_infobip_record_id_inbound_messages_infob~",
                table: "per_image_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_in_thread_authentication_reply_inbound",
                table: "per_in_thread_authentication_reply_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_per_inbound_messages_infobip_type",
                table: "per_inbound_messages_infobip",
                column: "type");

            migrationBuilder.CreateIndex(
                name: "per_uk_inbound_messages_infobip_webhook_receipt",
                table: "per_inbound_messages_infobip",
                column: "record_id_webhook_receipts_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_per_infected_content_messages_infobip_record_id_inbound_mes~",
                table: "per_infected_content_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_ix_intento_envio_infobip_estado_fecha",
                table: "per_intentos_envio_mensaje_infobip",
                columns: new[] { "id_estado", "fecha_inicio" });

            migrationBuilder.CreateIndex(
                name: "per_ix_intento_envio_infobip_message",
                table: "per_intentos_envio_mensaje_infobip",
                column: "message_id_infobip");

            migrationBuilder.CreateIndex(
                name: "per_uk_intento_envio_infobip_numero",
                table: "per_intentos_envio_mensaje_infobip",
                columns: new[] { "id_envio_mensaje", "numero_intento" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_interactive_button_reply_messages_inbound",
                table: "per_interactive_button_reply_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_interactive_list_reply_messages_inbound",
                table: "per_interactive_list_reply_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_per_location_messages_infobip_record_id_inbound_messages_in~",
                table: "per_location_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_message_contexts_infobip_inbound_message",
                table: "per_message_contexts_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_message_referrals_infobip_inbound_message",
                table: "per_message_referrals_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_order_messages_inbound",
                table: "per_order_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_order_product_items_parent_index",
                table: "per_order_product_items_infobip",
                columns: new[] { "record_id_order_messages_infobip", "product_item_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_payment_confirmation_messages_inbound",
                table: "per_payment_confirmation_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_ix_proc_entrada_infobip_estado_fecha",
                table: "per_procesamientos_mensaje_entrante_infobip",
                columns: new[] { "id_estado", "fecha_creacion" });

            migrationBuilder.CreateIndex(
                name: "per_uk_proc_entrada_infobip_mensaje",
                table: "per_procesamientos_mensaje_entrante_infobip",
                column: "id_mensaje",
                unique: true,
                filter: "id_mensaje IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "per_uk_proc_entrada_infobip_webhook",
                table: "per_procesamientos_mensaje_entrante_infobip",
                column: "id_webhook_receipt_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_reaction_messages_inbound",
                table: "per_reaction_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_shared_contacts_infobip_parent_index",
                table: "per_shared_contacts_infobip",
                columns: new[] { "record_id_contact_messages_infobip", "contact_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_per_sticker_messages_infobip_record_id_inbound_messages_inf~",
                table: "per_sticker_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_per_text_messages_infobip_record_id_inbound_messages_infobip",
                table: "per_text_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_per_unsupported_messages_infobip_record_id_inbound_messages~",
                table: "per_unsupported_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_per_video_messages_infobip_record_id_inbound_messages_infob~",
                table: "per_video_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_per_voice_messages_infobip_record_id_inbound_messages_infob~",
                table: "per_voice_messages_infobip",
                column: "record_id_inbound_messages_infobip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "per_uk_webhook_receipts_infobip_message_id",
                table: "per_webhook_receipts_infobip",
                column: "message_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "per_audio_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_button_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_call_permission_reply_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_contact_addresses_infobip");

            migrationBuilder.DropTable(
                name: "per_contact_emails_infobip");

            migrationBuilder.DropTable(
                name: "per_contact_phones_infobip");

            migrationBuilder.DropTable(
                name: "per_contact_urls_infobip");

            migrationBuilder.DropTable(
                name: "per_document_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_flow_response_nodes_infobip");

            migrationBuilder.DropTable(
                name: "per_image_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_in_thread_authentication_reply_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_infected_content_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_intentos_envio_mensaje_infobip");

            migrationBuilder.DropTable(
                name: "per_interactive_button_reply_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_interactive_list_reply_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_location_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_message_contexts_infobip");

            migrationBuilder.DropTable(
                name: "per_message_referrals_infobip");

            migrationBuilder.DropTable(
                name: "per_order_product_items_infobip");

            migrationBuilder.DropTable(
                name: "per_payment_confirmation_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_procesamientos_mensaje_entrante_infobip");

            migrationBuilder.DropTable(
                name: "per_reaction_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_sticker_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_text_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_unsupported_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_video_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_voice_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_shared_contacts_infobip");

            migrationBuilder.DropTable(
                name: "per_flow_reply_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_estados_intento_envio_mensaje_infobip");

            migrationBuilder.DropTable(
                name: "per_order_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_estados_procesamiento_mensaje_entrante_infobip");

            migrationBuilder.DropTable(
                name: "per_contact_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_inbound_messages_infobip");

            migrationBuilder.DropTable(
                name: "per_message_types_infobip");

            migrationBuilder.DropTable(
                name: "per_webhook_receipts_infobip");
        }
    }
}
